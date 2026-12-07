using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Services;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    /// <summary>
    /// Đơn đặt mua / quan tâm (OCOP, thiết bị mua trực tiếp): danh sách, chi tiết, lịch sử thao tác,
    /// khiếu nại / đổi trả. Quản trị Sàn phản hồi hoặc đóng khiếu nại; trạng thái đơn do nhà cung ứng cập nhật.
    /// </summary>
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class OcopOrdersAdminController : Controller
    {
        private const int PageSize = 20;
        private readonly AppDbContext _context;
        private readonly INotificationQueueService _notifQueue;

        public OcopOrdersAdminController(AppDbContext context, INotificationQueueService notifQueue)
        {
            _context = context;
            _notifQueue = notifQueue;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int? status, bool khieuNai = false, int page = 1)
        {
            var q = from o in _context.OcopOrderRequests.AsNoTracking()
                    join p in _context.SanPhamCNTBs.AsNoTracking() on o.ProductId equals p.ID into pj
                    from p in pj.DefaultIfEmpty()
                    join n in _context.NhaCungUngs.AsNoTracking() on o.SupplierId equals n.CungUngId into nj
                    from n in nj.DefaultIfEmpty()
                    select new CmsOcopOrderRow
                    {
                        Id = o.Id, NgayTao = o.NgayTao, StatusId = o.StatusId, HoTen = o.HoTen, DienThoai = o.DienThoai,
                        SoLuong = o.SoLuong, GiaTriDon = o.GiaTriDon, TrangThaiThanhToan = o.TrangThaiThanhToan,
                        SanPham = p != null ? p.Name : null, NhaCungUng = n != null ? n.FullName : null,
                        KhieuNaiMo = _context.OcopOrderComplaints.Count(c => c.OrderId == o.Id && c.TrangThai != OcopOrderComplaint.DaDong)
                    };

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                q = q.Where(x => x.HoTen.Contains(s) || x.DienThoai.Contains(s)
                    || (x.SanPham != null && x.SanPham.Contains(s)) || (x.NhaCungUng != null && x.NhaCungUng.Contains(s)));
            }
            if (status is >= 1 and <= 4) q = q.Where(x => x.StatusId == status);
            if (khieuNai) q = q.Where(x => x.KhieuNaiMo > 0);

            var total = await q.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);
            var rows = await q.OrderByDescending(x => x.NgayTao).Skip((page - 1) * PageSize).Take(PageSize).ToListAsync();

            ViewBag.Search = search;
            ViewBag.Status = status;
            ViewBag.KhieuNai = khieuNai;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.Total = total;
            ViewBag.OpenComplaints = await _context.OcopOrderComplaints.CountAsync(c => c.TrangThai != OcopOrderComplaint.DaDong);
            return View(rows);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.OcopOrderRequests.AsNoTracking().FirstOrDefaultAsync(o => o.Id == id);
            if (order == null) return NotFound();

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

        /// <summary>Quản trị Sàn phản hồi khiếu nại / đổi trả, có thể đóng luôn.</summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Reply(int complaintId, string? phanHoi, bool dong = false)
        {
            var complaint = await _context.OcopOrderComplaints.FirstOrDefaultAsync(c => c.Id == complaintId);
            if (complaint == null) return NotFound();
            var order = await _context.OcopOrderRequests.AsNoTracking().FirstOrDefaultAsync(o => o.Id == complaint.OrderId);
            if (order == null) return NotFound();

            if (complaint.TrangThai == OcopOrderComplaint.DaDong)
            {
                TempData["Error"] = "Khiếu nại đã đóng.";
                return RedirectToAction(nameof(Details), new { id = order.Id });
            }
            if (string.IsNullOrWhiteSpace(phanHoi) && !dong)
            {
                TempData["Error"] = "Vui lòng nhập nội dung phản hồi.";
                return RedirectToAction(nameof(Details), new { id = order.Id });
            }

            int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var adminId);
            var text = phanHoi?.Trim();
            if (text is { Length: > 2000 }) text = text[..2000];
            var loai = OcopOrderComplaint.LoaiText(complaint.Loai).ToLower();

            if (!string.IsNullOrWhiteSpace(text))
            {
                complaint.PhanHoi = text;
                complaint.NguoiPhanHoi = adminId > 0 ? adminId : null;
                complaint.VaiTroPhanHoi = OcopOrderLog.VaiTroQuanTri;
                complaint.NgayPhanHoi = DateTime.Now;
                complaint.TrangThai = OcopOrderComplaint.DaPhanHoi;
                OcopOrderLog.Add(_context, order.Id, "Quản trị Sàn phản hồi " + loai, null, null, text, adminId > 0 ? adminId : null, OcopOrderLog.VaiTroQuanTri);
            }
            if (dong)
            {
                complaint.TrangThai = OcopOrderComplaint.DaDong;
                complaint.NgayDong = DateTime.Now;
                OcopOrderLog.Add(_context, order.Id, "Quản trị Sàn đóng " + loai, null, null, null, adminId > 0 ? adminId : null, OcopOrderLog.VaiTroQuanTri);
            }
            await _context.SaveChangesAsync();

            var title = $"Sàn {(dong ? "đã xử lý, đóng" : "phản hồi")} {loai} đơn {order.MaDon}";
            var content = string.IsNullOrWhiteSpace(text) ? $"Trung tâm (Sàn) đã đóng {loai} của đơn {order.MaDon}." : $"Trung tâm (Sàn) phản hồi: {text}";
            var url = $"/OcopOrder/Details/{order.Id}";
            if (order.NguoiTao.HasValue)
                await _notifQueue.QueueAsync(order.NguoiTao.Value, null, title, content, NotificationChannel.Email, url);
            var supplierUserId = order.SupplierId.HasValue
                ? await _context.NhaCungUngs.AsNoTracking().Where(n => n.CungUngId == order.SupplierId.Value).Select(n => n.UserId).FirstOrDefaultAsync()
                : null;
            if (supplierUserId.HasValue)
                await _notifQueue.QueueAsync(supplierUserId.Value, null, title, content, NotificationChannel.Email, url);

            TempData["Success"] = dong ? "Đã đóng khiếu nại, đổi trả." : "Đã gửi phản hồi cho người mua và nhà cung ứng.";
            return RedirectToAction(nameof(Details), new { id = order.Id });
        }
    }

    public class CmsOcopOrderRow
    {
        public int Id { get; set; }
        public DateTime NgayTao { get; set; }
        public int StatusId { get; set; }
        public string HoTen { get; set; } = "";
        public string DienThoai { get; set; } = "";
        public int SoLuong { get; set; }
        public decimal? GiaTriDon { get; set; }
        public int TrangThaiThanhToan { get; set; }
        public string? SanPham { get; set; }
        public string? NhaCungUng { get; set; }
        public int KhieuNaiMo { get; set; }
        public string MaDon => OcopOrderRequest.FormatMaDon(Id, NgayTao);
    }
}
