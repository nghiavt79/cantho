using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.RegularExpressions;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Services;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Controllers
{
    // Standalone request flow for OCOP products (Người mua gửi yêu cầu -> NCC liên hệ/xác nhận trực tiếp).
    // Intentionally does NOT go through Project/WorkflowService (the 14-step "chuyển giao công nghệ" process),
    // since buying OCOP specialty goods is a simple retail transaction, not a technology transfer negotiation.
    [Authorize]
    public class OcopOrderController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly Services.INotificationQueueService _notifQueue;
        private const int ProductTypeThietBi = 2;
        private const int ProductTypeOcop = 4;

        public OcopOrderController(AppDbContext context, UserManager<ApplicationUser> userManager, Services.INotificationQueueService notifQueue)
        {
            _context = context;
            _userManager = userManager;
            _notifQueue = notifQueue;
        }

        private int GetCurrentUserId()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            {
                throw new UnauthorizedAccessException("Invalid user ID");
            }
            return userId;
        }

        private static bool IsDirectInquiryProduct(SanPhamCNTB product)
            => product.ProductType == ProductTypeOcop
               || (product.ProductType == ProductTypeThietBi && product.CanDirectInquiry == true);

        private static string ProductTypeLabel(int? productType) => productType switch
        {
            ProductTypeThietBi => "Thiết bị",
            ProductTypeOcop => "OCOP",
            _ => "Sản phẩm"
        };

        private static string StripHtml(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            var text = Regex.Replace(value, "<.*?>", " ");
            text = WebUtility.HtmlDecode(text);
            return Regex.Replace(text, @"\s+", " ").Trim();
        }

        private static string BuildGiaThamKhao(SanPhamCNTB product)
        {
            var giaBanDuKien = StripHtml(product.GiaBanDuKien);
            if (!string.IsNullOrWhiteSpace(giaBanDuKien)) return giaBanDuKien;

            if (product.SellPrice.HasValue && product.SellPrice.Value > 0)
                return $"{product.SellPrice.Value:N0} {product.Currency}".Trim();

            if (product.OriginalPrice.HasValue && product.OriginalPrice.Value > 0)
                return $"{product.OriginalPrice.Value:N0} {product.Currency}".Trim();

            return "Liên hệ báo giá";
        }

        // GET: /OcopOrder/Create?productId=18
        [HttpGet]
        public async Task<IActionResult> Create(int productId)
        {
            var product = await _context.SanPhamCNTBs.AsNoTracking()
                .FirstOrDefaultAsync(p => p.ID == productId);

            if (product == null || !IsDirectInquiryProduct(product)) return NotFound();

            var user = await _userManager.GetUserAsync(User);
            var model = new OcopOrderRequest
            {
                ProductId = productId,
                RequestProductType = product.ProductType,
                SupplierId = product.NCUId,
                GiaThamKhao = BuildGiaThamKhao(product),
                SoLuong = 1
            };

            if (user != null)
            {
                model.HoTen = user.FullName ?? "";
                model.DienThoai = user.Phone ?? user.PhoneNumber ?? "";
                model.Email = user.Email ?? "";
                model.DiaChiGiao = user.DiaChi ?? "";
            }

            ViewBag.Product = product;
            return View(model);
        }

        // POST: /OcopOrder/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(OcopOrderRequest model)
        {
            var product = await _context.SanPhamCNTBs.AsNoTracking()
                .FirstOrDefaultAsync(p => p.ID == model.ProductId);

            if (product == null || !IsDirectInquiryProduct(product)) return NotFound();

            if (ModelState.IsValid)
            {
                var userId = GetCurrentUserId();

                model.SupplierId = product.NCUId;
                model.RequestProductType = product.ProductType;
                model.GiaThamKhao = BuildGiaThamKhao(product);
                model.NguoiTao = userId;
                model.NgayTao = DateTime.Now;
                model.HinhThucThanhToan = 1; // Legacy column; the platform does not manage payment.
                model.StatusId = 1; // Mới gửi yêu cầu

                _context.OcopOrderRequests.Add(model);
                await _context.SaveChangesAsync();
                OcopOrderLog.Add(_context, model.Id, "Người mua gửi yêu cầu", null, OcopOrderLog.MoiGui,
                    $"Số lượng {model.SoLuong}; liên hệ {model.DienThoai}", userId, OcopOrderLog.VaiTroNguoiMua);
                await _context.SaveChangesAsync();

                if (product.NCUId.HasValue)
                {
                    var supplier = await _context.NhaCungUngs.AsNoTracking()
                        .FirstOrDefaultAsync(x => x.CungUngId == product.NCUId.Value);
                    if (supplier?.UserId.HasValue == true)
                    {
                        await _notifQueue.QueueAsync(supplier.UserId.Value, null,
                            $"Có yêu cầu đặt mua / quan tâm {ProductTypeLabel(product.ProductType)} mới",
                            $"{model.HoTen} vừa gửi yêu cầu đặt mua / quan tâm {model.SoLuong} \"{product.Name}\" (đơn {model.MaDon}). Vui lòng liên hệ khách hàng qua {model.DienThoai} để trao đổi và xác nhận trực tiếp.",
                            Enums.NotificationChannel.Email, $"/OcopOrder/Details/{model.Id}");
                    }
                }

                return RedirectToAction("Success", new { id = model.Id });
            }

            ViewBag.Product = product;
            return View(model);
        }

        // GET: /OcopOrder/Success/5
        [HttpGet]
        public async Task<IActionResult> Success(int id)
        {
            var userId = GetCurrentUserId();
            var order = await _context.OcopOrderRequests.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id && o.NguoiTao == userId);

            if (order == null) return NotFound();

            var product = await _context.SanPhamCNTBs.AsNoTracking()
                .FirstOrDefaultAsync(p => p.ID == order.ProductId);

            ViewBag.Product = product;

            return View(order);
        }

        // GET: /OcopOrder/Index — "Yêu cầu đặt mua OCOP của tôi" (buyer)
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = GetCurrentUserId();

            var orders = await (
                from o in _context.OcopOrderRequests.AsNoTracking()
                where o.NguoiTao == userId
                join p in _context.SanPhamCNTBs.AsNoTracking() on o.ProductId equals p.ID into products
                from p in products.DefaultIfEmpty()
                join n in _context.NhaCungUngs.AsNoTracking() on o.SupplierId equals n.CungUngId into suppliers
                from n in suppliers.DefaultIfEmpty()
                orderby o.NgayTao descending
                select new OcopOrderVm
                {
                    Id = o.Id,
                    ProductId = o.ProductId,
                    RequestProductType = o.RequestProductType ?? (p != null ? p.ProductType : null),
                    ProductName = p != null ? p.Name ?? "" : "",
                    GiaThamKhao = o.GiaThamKhao,
                    HoTen = o.HoTen,
                    DienThoai = o.DienThoai,
                    DiaChiGiao = o.DiaChiGiao,
                    SoLuong = o.SoLuong,
                    GhiChu = o.GhiChu,
                    StatusId = o.StatusId,
                    HinhThucThanhToan = o.HinhThucThanhToan,
                    NgayTao = o.NgayTao,
                    GiaTriDon = o.GiaTriDon,
                    TrangThaiThanhToan = o.TrangThaiThanhToan,
                    NgayThanhToan = o.NgayThanhToan,
                    CoKhieuNaiMo = _context.OcopOrderComplaints.Any(c => c.OrderId == o.Id && c.TrangThai != OcopOrderComplaint.DaDong),
                    SoTaiKhoan = n != null ? n.SoTaiKhoan : null,
                    TenNganHang = n != null ? n.TenNganHang : null,
                    ChuTaiKhoan = n != null ? n.ChuTaiKhoan : null
                }).ToListAsync();

            return View(orders);
        }

        // GET: /OcopOrder/Manage — quản lý yêu cầu khách gửi (nhà cung ứng)
        [HttpGet]
        public async Task<IActionResult> Manage()
        {
            var userId = GetCurrentUserId();
            var supplierId = await _context.NhaCungUngs.AsNoTracking()
                .Where(n => n.UserId == userId)
                .Select(n => (int?)n.CungUngId)
                .FirstOrDefaultAsync();

            if (!supplierId.HasValue) return Forbid();

            var orders = await (
                from o in _context.OcopOrderRequests.AsNoTracking()
                where o.SupplierId == supplierId.Value
                join p in _context.SanPhamCNTBs.AsNoTracking() on o.ProductId equals p.ID into products
                from p in products.DefaultIfEmpty()
                orderby o.NgayTao descending
                select new OcopOrderVm
                {
                    Id = o.Id,
                    ProductId = o.ProductId,
                    RequestProductType = o.RequestProductType ?? (p != null ? p.ProductType : null),
                    ProductName = p != null ? p.Name ?? "" : "",
                    GiaThamKhao = o.GiaThamKhao,
                    HoTen = o.HoTen,
                    DienThoai = o.DienThoai,
                    DiaChiGiao = o.DiaChiGiao,
                    SoLuong = o.SoLuong,
                    GhiChu = o.GhiChu,
                    StatusId = o.StatusId,
                    HinhThucThanhToan = o.HinhThucThanhToan,
                    NgayTao = o.NgayTao,
                    GiaTriDon = o.GiaTriDon,
                    TrangThaiThanhToan = o.TrangThaiThanhToan,
                    NgayThanhToan = o.NgayThanhToan,
                    CoKhieuNaiMo = _context.OcopOrderComplaints.Any(c => c.OrderId == o.Id && c.TrangThai != OcopOrderComplaint.DaDong)
                }).ToListAsync();

            return View(orders);
        }

        private async Task<int?> GetSupplierIdAsync(int userId)
            => await _context.NhaCungUngs.AsNoTracking()
                .Where(n => n.UserId == userId)
                .Select(n => (int?)n.CungUngId)
                .FirstOrDefaultAsync();

        private async Task<string> ProductNameAsync(int productId)
            => await _context.SanPhamCNTBs.AsNoTracking().Where(p => p.ID == productId).Select(p => p.Name).FirstOrDefaultAsync() ?? "";

        private async Task<int?> SupplierUserIdAsync(int? supplierId)
            => supplierId.HasValue
                ? await _context.NhaCungUngs.AsNoTracking().Where(n => n.CungUngId == supplierId.Value).Select(n => n.UserId).FirstOrDefaultAsync()
                : null;

        // POST: /OcopOrder/UpdateStatus — nhà cung ứng xác nhận / hoàn tất / hủy (hủy phải ghi lý do)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, int statusId, string? lyDo, string? returnTo)
        {
            var userId = GetCurrentUserId();
            var supplierId = await GetSupplierIdAsync(userId);
            if (!supplierId.HasValue) return Forbid();

            var order = await _context.OcopOrderRequests
                .FirstOrDefaultAsync(o => o.Id == id && o.SupplierId == supplierId.Value);
            if (order == null) return NotFound();

            // Chuyển hợp lệ: Mới gửi -> Đã xác nhận / Đã hủy; Đã xác nhận -> Hoàn tất / Đã hủy
            var allowed = (order.StatusId, statusId) is
                (OcopOrderLog.MoiGui, OcopOrderLog.DaXacNhan) or (OcopOrderLog.MoiGui, OcopOrderLog.DaHuy) or
                (OcopOrderLog.DaXacNhan, OcopOrderLog.HoanTat) or (OcopOrderLog.DaXacNhan, OcopOrderLog.DaHuy);
            if (!allowed)
            {
                TempData["ErrorMessage"] = "Không thể chuyển đơn sang trạng thái này.";
                return BackTo(returnTo, id);
            }
            if (statusId == OcopOrderLog.DaHuy && string.IsNullOrWhiteSpace(lyDo))
            {
                TempData["ErrorMessage"] = "Vui lòng ghi lý do hủy đơn.";
                return BackTo(returnTo, id);
            }

            var from = order.StatusId;
            order.StatusId = statusId;
            order.NguoiSua = userId;
            order.NgaySua = DateTime.Now;
            if (statusId == OcopOrderLog.HoanTat && order.GiaTriDon == null)
                order.GiaTriDon = OcopOrderRequest.UocTinhGiaTri(order.GiaThamKhao, order.SoLuong);

            var hanhDong = statusId switch
            {
                OcopOrderLog.DaXacNhan => "Nhà cung ứng xác nhận đơn",
                OcopOrderLog.HoanTat => "Nhà cung ứng đánh dấu hoàn tất",
                _ => "Nhà cung ứng hủy đơn"
            };
            OcopOrderLog.Add(_context, order.Id, hanhDong, from, statusId,
                statusId == OcopOrderLog.DaHuy ? "Lý do: " + lyDo!.Trim() : null, userId, OcopOrderLog.VaiTroNhaCungUng);
            await _context.SaveChangesAsync();

            if (order.NguoiTao.HasValue)
            {
                var productName = await ProductNameAsync(order.ProductId);
                var (title, content) = statusId switch
                {
                    OcopOrderLog.DaXacNhan => ($"Đơn {order.MaDon} đã được nhà cung ứng xác nhận",
                        $"Nhà cung ứng đã xác nhận yêu cầu đặt mua / quan tâm \"{productName}\" (số lượng {order.SoLuong}) và sẽ liên hệ trao đổi giao nhận."),
                    OcopOrderLog.HoanTat => ($"Đơn {order.MaDon} đã hoàn tất",
                        $"Đơn đặt mua / quan tâm \"{productName}\" đã hoàn tất. Nếu có vấn đề về sản phẩm, bạn có thể gửi khiếu nại hoặc yêu cầu đổi trả tại trang chi tiết đơn."),
                    _ => ($"Đơn {order.MaDon} đã bị hủy",
                        $"Nhà cung ứng đã hủy yêu cầu đặt mua / quan tâm \"{productName}\". Lý do: {lyDo!.Trim()}")
                };
                await _notifQueue.QueueAsync(order.NguoiTao.Value, null, title, content,
                    Enums.NotificationChannel.Email, $"/OcopOrder/Details/{order.Id}");
            }

            TempData["SuccessMessage"] = hanhDong + ".";
            return BackTo(returnTo, id);
        }

        // POST: /OcopOrder/UpdatePayment — nhà cung ứng cập nhật giá trị đơn và trạng thái thanh toán (A.5.2)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePayment(int id, decimal? giaTriDon, bool daThanhToan, string? returnTo)
        {
            var userId = GetCurrentUserId();
            var supplierId = await GetSupplierIdAsync(userId);
            if (!supplierId.HasValue) return Forbid();

            var order = await _context.OcopOrderRequests
                .FirstOrDefaultAsync(o => o.Id == id && o.SupplierId == supplierId.Value);
            if (order == null) return NotFound();
            if (giaTriDon.HasValue && giaTriDon.Value < 0) return BadRequest();
            if (order.StatusId == OcopOrderLog.DaHuy) return BackTo(returnTo, id);

            var paid = daThanhToan ? 1 : 0;
            if (order.GiaTriDon == giaTriDon && order.TrangThaiThanhToan == paid) return BackTo(returnTo, id);

            order.GiaTriDon = giaTriDon;
            if (paid != order.TrangThaiThanhToan)
            {
                order.TrangThaiThanhToan = paid;
                order.NgayThanhToan = daThanhToan ? DateTime.Now : null;
            }
            order.NguoiSua = userId;
            order.NgaySua = DateTime.Now;
            OcopOrderLog.Add(_context, order.Id, "Cập nhật giá trị, thanh toán", null, null,
                $"Giá trị đơn: {(giaTriDon.HasValue ? giaTriDon.Value.ToString("N0") + " đồng" : "chưa nhập")}; {(daThanhToan ? "đã thanh toán" : "chưa thanh toán")}",
                userId, OcopOrderLog.VaiTroNhaCungUng);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Đã lưu giá trị đơn và thanh toán.";
            return BackTo(returnTo, id);
        }

        // POST: /OcopOrder/Cancel — người mua tự hủy khi đơn còn "Mới gửi"
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string? lyDo, string? returnTo)
        {
            var userId = GetCurrentUserId();
            var order = await _context.OcopOrderRequests
                .FirstOrDefaultAsync(o => o.Id == id && o.NguoiTao == userId);

            if (order == null) return NotFound();

            if (order.StatusId == OcopOrderLog.MoiGui)
            {
                order.StatusId = OcopOrderLog.DaHuy;
                order.NguoiSua = userId;
                order.NgaySua = DateTime.Now;
                OcopOrderLog.Add(_context, order.Id, "Người mua hủy đơn", OcopOrderLog.MoiGui, OcopOrderLog.DaHuy,
                    string.IsNullOrWhiteSpace(lyDo) ? null : "Lý do: " + lyDo.Trim(), userId, OcopOrderLog.VaiTroNguoiMua);
                await _context.SaveChangesAsync();

                var supplierUserId = await SupplierUserIdAsync(order.SupplierId);
                if (supplierUserId.HasValue)
                {
                    var product = await _context.SanPhamCNTBs.AsNoTracking()
                        .FirstOrDefaultAsync(p => p.ID == order.ProductId);
                    await _notifQueue.QueueAsync(supplierUserId.Value, null,
                        $"Khách hàng đã huỷ yêu cầu đặt mua / quan tâm {ProductTypeLabel(order.RequestProductType ?? product?.ProductType)}",
                        $"{order.HoTen} đã huỷ yêu cầu đặt mua / quan tâm \"{product?.Name}\" (đơn {order.MaDon})."
                            + (string.IsNullOrWhiteSpace(lyDo) ? "" : $" Lý do: {lyDo.Trim()}"),
                        Enums.NotificationChannel.Email, $"/OcopOrder/Details/{order.Id}");
                }
                TempData["SuccessMessage"] = "Đã hủy đơn.";
            }

            return returnTo == "details" ? RedirectToAction("Details", new { id }) : RedirectToAction("Index");
        }

        // GET: /OcopOrder/Details/5 — chi tiết đơn, lịch sử, khiếu nại (người mua hoặc nhà cung ứng của đơn)
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var userId = GetCurrentUserId();
            var order = await _context.OcopOrderRequests.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

            var supplierId = await GetSupplierIdAsync(userId);
            var isBuyer = order.NguoiTao == userId;
            var isSupplier = supplierId.HasValue && order.SupplierId == supplierId.Value;
            if (!isBuyer && !isSupplier) return NotFound();

            ViewBag.IsBuyer = isBuyer;
            ViewBag.IsSupplier = isSupplier;
            ViewBag.Product = await _context.SanPhamCNTBs.AsNoTracking().FirstOrDefaultAsync(p => p.ID == order.ProductId);
            ViewBag.Supplier = order.SupplierId.HasValue
                ? await _context.NhaCungUngs.AsNoTracking().FirstOrDefaultAsync(n => n.CungUngId == order.SupplierId.Value)
                : null;
            ViewBag.History = await _context.OcopOrderHistories.AsNoTracking()
                .Where(h => h.OrderId == id).OrderBy(h => h.NgayTao).ThenBy(h => h.Id).ToListAsync();
            ViewBag.Complaints = await _context.OcopOrderComplaints.AsNoTracking()
                .Where(c => c.OrderId == id).OrderByDescending(c => c.NgayTao).ToListAsync();
            return View(order);
        }

        // POST: /OcopOrder/Complain — người mua gửi khiếu nại / yêu cầu đổi trả (đơn đã xác nhận hoặc hoàn tất)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Complain(int id, int loai, string? noiDung)
        {
            var userId = GetCurrentUserId();
            var order = await _context.OcopOrderRequests.FirstOrDefaultAsync(o => o.Id == id && o.NguoiTao == userId);
            if (order == null) return NotFound();

            if (order.StatusId != OcopOrderLog.DaXacNhan && order.StatusId != OcopOrderLog.HoanTat)
            {
                TempData["ErrorMessage"] = "Chỉ gửi khiếu nại, đổi trả cho đơn đã xác nhận hoặc đã hoàn tất.";
                return RedirectToAction("Details", new { id });
            }
            if (string.IsNullOrWhiteSpace(noiDung) || noiDung.Trim().Length < 10)
            {
                TempData["ErrorMessage"] = "Vui lòng mô tả nội dung khiếu nại, đổi trả (ít nhất 10 ký tự).";
                return RedirectToAction("Details", new { id });
            }
            if (await _context.OcopOrderComplaints.AnyAsync(c => c.OrderId == id && c.TrangThai != OcopOrderComplaint.DaDong))
            {
                TempData["ErrorMessage"] = "Đơn đang có một khiếu nại, đổi trả chưa đóng.";
                return RedirectToAction("Details", new { id });
            }

            loai = loai == OcopOrderComplaint.LoaiDoiTra ? OcopOrderComplaint.LoaiDoiTra : OcopOrderComplaint.LoaiKhieuNai;
            var text = noiDung.Trim();
            if (text.Length > 2000) text = text[..2000];
            _context.OcopOrderComplaints.Add(new OcopOrderComplaint
            {
                OrderId = id, Loai = loai, NoiDung = text, TrangThai = OcopOrderComplaint.MoiGui,
                NguoiTao = userId, NgayTao = DateTime.Now
            });
            OcopOrderLog.Add(_context, id, "Người mua gửi " + OcopOrderComplaint.LoaiText(loai).ToLower(), null, null, text, userId, OcopOrderLog.VaiTroNguoiMua);
            await _context.SaveChangesAsync();

            var productName = await ProductNameAsync(order.ProductId);
            var title = $"{OcopOrderComplaint.LoaiText(loai)} đơn {order.MaDon}";
            var content = $"{order.HoTen} gửi {OcopOrderComplaint.LoaiText(loai).ToLower()} cho đơn \"{productName}\": {text}";
            var supplierUserId = await SupplierUserIdAsync(order.SupplierId);
            if (supplierUserId.HasValue)
                await _notifQueue.QueueAsync(supplierUserId.Value, null, title, content, Enums.NotificationChannel.Email, $"/OcopOrder/Details/{id}");
            await _notifQueue.QueueToAdminsAsync(null, title, content, $"/cms/OcopOrdersAdmin/Details/{id}");

            TempData["SuccessMessage"] = "Đã gửi " + OcopOrderComplaint.LoaiText(loai).ToLower() + ". Nhà cung ứng và Sàn sẽ phản hồi.";
            return RedirectToAction("Details", new { id });
        }

        // POST: /OcopOrder/ReplyComplaint — nhà cung ứng phản hồi khiếu nại / đổi trả
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ReplyComplaint(int complaintId, string? phanHoi)
        {
            var userId = GetCurrentUserId();
            var supplierId = await GetSupplierIdAsync(userId);
            if (!supplierId.HasValue) return Forbid();

            var complaint = await _context.OcopOrderComplaints.FirstOrDefaultAsync(c => c.Id == complaintId);
            if (complaint == null) return NotFound();
            var order = await _context.OcopOrderRequests.AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == complaint.OrderId && o.SupplierId == supplierId.Value);
            if (order == null) return NotFound();

            if (complaint.TrangThai == OcopOrderComplaint.DaDong || string.IsNullOrWhiteSpace(phanHoi))
            {
                TempData["ErrorMessage"] = string.IsNullOrWhiteSpace(phanHoi) ? "Vui lòng nhập nội dung phản hồi." : "Khiếu nại đã đóng.";
                return RedirectToAction("Details", new { id = order.Id });
            }

            var text = phanHoi.Trim();
            if (text.Length > 2000) text = text[..2000];
            complaint.PhanHoi = text;
            complaint.NguoiPhanHoi = userId;
            complaint.VaiTroPhanHoi = OcopOrderLog.VaiTroNhaCungUng;
            complaint.NgayPhanHoi = DateTime.Now;
            complaint.TrangThai = OcopOrderComplaint.DaPhanHoi;
            OcopOrderLog.Add(_context, order.Id, "Nhà cung ứng phản hồi " + OcopOrderComplaint.LoaiText(complaint.Loai).ToLower(), null, null, text, userId, OcopOrderLog.VaiTroNhaCungUng);
            await _context.SaveChangesAsync();

            var title = $"Phản hồi {OcopOrderComplaint.LoaiText(complaint.Loai).ToLower()} đơn {order.MaDon}";
            var content = $"Nhà cung ứng phản hồi: {text}";
            if (order.NguoiTao.HasValue)
                await _notifQueue.QueueAsync(order.NguoiTao.Value, null, title, content, Enums.NotificationChannel.Email, $"/OcopOrder/Details/{order.Id}");
            await _notifQueue.QueueToAdminsAsync(null, title, content, $"/cms/OcopOrdersAdmin/Details/{order.Id}");

            TempData["SuccessMessage"] = "Đã gửi phản hồi cho khách hàng.";
            return RedirectToAction("Details", new { id = order.Id });
        }

        // POST: /OcopOrder/CloseComplaint — người mua xác nhận đã giải quyết, đóng khiếu nại
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CloseComplaint(int complaintId)
        {
            var userId = GetCurrentUserId();
            var complaint = await _context.OcopOrderComplaints.FirstOrDefaultAsync(c => c.Id == complaintId && c.NguoiTao == userId);
            if (complaint == null) return NotFound();

            if (complaint.TrangThai != OcopOrderComplaint.DaDong)
            {
                complaint.TrangThai = OcopOrderComplaint.DaDong;
                complaint.NgayDong = DateTime.Now;
                OcopOrderLog.Add(_context, complaint.OrderId, "Người mua xác nhận đã giải quyết, đóng " + OcopOrderComplaint.LoaiText(complaint.Loai).ToLower(),
                    null, null, null, userId, OcopOrderLog.VaiTroNguoiMua);
                await _context.SaveChangesAsync();

                var order = await _context.OcopOrderRequests.AsNoTracking().FirstOrDefaultAsync(o => o.Id == complaint.OrderId);
                var supplierUserId = await SupplierUserIdAsync(order?.SupplierId);
                if (order != null && supplierUserId.HasValue)
                    await _notifQueue.QueueAsync(supplierUserId.Value, null,
                        $"Khách hàng đã đóng {OcopOrderComplaint.LoaiText(complaint.Loai).ToLower()} đơn {order.MaDon}",
                        "Khách hàng xác nhận vấn đề đã được giải quyết.", Enums.NotificationChannel.Email, $"/OcopOrder/Details/{order.Id}");
            }

            TempData["SuccessMessage"] = "Đã đóng khiếu nại, đổi trả.";
            return RedirectToAction("Details", new { id = complaint.OrderId });
        }

        private IActionResult BackTo(string? returnTo, int id)
            => returnTo == "details" ? RedirectToAction("Details", new { id }) : RedirectToAction("Manage");
    }
}
