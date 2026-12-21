using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Controllers;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Helpers;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    // ── DTOs ──
    public class NhaCungUngListItem
    {
        public int CungUngId { get; set; }
        public string? FullName { get; set; }
        public string? HinhDaiDien { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? NguoiDaiDien { get; set; }
        public string? DiaChi { get; set; }
        public bool? IsActivated { get; set; }
        public int? UserId { get; set; }
        public string? OwnerUserName { get; set; }
        public int? StatusId { get; set; }
        public string? StatusTitle { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? Created { get; set; }
        public string? PublicUrl { get; set; }
    }

    public class NhaCungUngFormVm
    {
        public int CungUngId { get; set; }
        public int? OriginalId { get; set; }   // id bản gốc VI khi tạo bản EN nhập tay
        public string? FullName { get; set; }
        public string? QueryString { get; set; }
        public string? HinhDaiDien { get; set; }
        public string? DiaChi { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Fax { get; set; }
        public string? Website { get; set; }
        public string? NguoiDaiDien { get; set; }
        public string? ChucVu { get; set; }
        public string? LinhVucId { get; set; }
        public string? ChucNangChinh { get; set; }
        public string? DichVu { get; set; }
        public string? SanPham { get; set; }
        public bool IsActivated { get; set; }
        public int? StatusId { get; set; }
        public int? Rating { get; set; }
        public int? ParentId { get; set; }
        public int? LanguageId { get; set; }
        public string? Keywords { get; set; }
        public string Domain { get; set; } = "abc.com";
        public int? SiteId { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime? Created { get; set; }

        // New fields
        public string? TenVietTat { get; set; }
        public string? LoaiHinhToChuc { get; set; }
        public string? MaSoThue { get; set; }
        public string? Logo { get; set; }
        public string? VideoUrl { get; set; }
        public string? ChungNhan { get; set; }

        // Thông tin nhận chuyển khoản
        public string? SoTaiKhoan { get; set; }
        public string? TenNganHang { get; set; }
        public string? ChuTaiKhoan { get; set; }
    }

    // ── Controller ──
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class NhaCungUngAdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private readonly ICntbMasterService _masterService;
        private readonly IExcelExportService _excelExport;

        public NhaCungUngAdminController(AppDbContext context, IConfiguration configuration, ICntbMasterService masterService, IExcelExportService excelExport)
        {
            _context = context;
            _configuration = configuration;
            _masterService = masterService;
            _excelExport = excelExport;
        }

        private int GetSiteId() =>
            int.TryParse(_configuration["AppSettings:SiteId"], out var id) ? id : 1;

        private string GetDomain() =>
            _configuration["AppSettings:Domain"] ?? "abc.com";

        private const string LogFunctionName = "NhaCungUng";
        private static readonly string[] LogFunctionAliases = { "Nhà Cung ứng" };

        private async Task WriteLog(int eventId, string content)
        {
            await CmsLogHelper.WriteLogAsync(_context, HttpContext, GetSiteId(),
                LogFunctionName, LogFunctionAliases, eventId, content);
        }

        // ── INDEX ──
        public async Task<IActionResult> Index(
            string? keyword, int? statusId, bool? isActivated,
            string? linhVuc, string? createdBy, int? siteId, string? dichVu,
            DateTime? createdFrom, DateTime? createdTo,
            string? sortBy, string? sortDir,
            int page = 1, int pageSize = 30)
        {
            var configSiteId = GetSiteId();
            var lang = CmsLangHelper.Current(HttpContext); // ngôn ngữ chung
            ViewBag.Lang = lang;
            ViewBag.LanguageId = lang;

            var query = _context.NhaCungUngs.AsNoTracking()
                .Where(n => (n.SiteId == null || n.SiteId == configSiteId)
                    && (n.LanguageId ?? 1) == lang);

            // Filters
            if (!string.IsNullOrWhiteSpace(keyword))
                query = query.Where(n => n.FullName != null && n.FullName.Contains(keyword));
            if (statusId.HasValue)
                query = query.Where(n => n.StatusId == statusId.Value);
            if (isActivated.HasValue)
                query = query.Where(n => n.IsActivated == isActivated.Value);
            if (!string.IsNullOrWhiteSpace(linhVuc))
                query = query.Where(n => n.LinhVucId != null && n.LinhVucId.Contains(linhVuc));
            if (!string.IsNullOrWhiteSpace(createdBy))
                query = query.Where(n => n.CreatedBy != null && n.CreatedBy.Contains(createdBy));
            if (siteId.HasValue)
                query = query.Where(n => n.SiteId == siteId.Value);
            if (!string.IsNullOrWhiteSpace(dichVu))
                query = query.Where(n => n.DichVu != null && n.DichVu.Contains(dichVu));
            if (createdFrom.HasValue)
                query = query.Where(n => n.Created >= createdFrom.Value);
            if (createdTo.HasValue)
                query = query.Where(n => n.Created <= createdTo.Value.AddDays(1));

            // Sort
            query = sortBy?.ToLower() switch
            {
                "fullname" => sortDir == "desc" ? query.OrderByDescending(n => n.FullName) : query.OrderBy(n => n.FullName),
                "phone" => sortDir == "desc" ? query.OrderByDescending(n => n.Phone) : query.OrderBy(n => n.Phone),
                "email" => sortDir == "desc" ? query.OrderByDescending(n => n.Email) : query.OrderBy(n => n.Email),
                "created" => sortDir == "desc" ? query.OrderByDescending(n => n.Created) : query.OrderBy(n => n.Created),
                _ => query.OrderByDescending(n => n.Created)
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Clamp(page, 1, Math.Max(1, totalPages));

            // Statuses
            var statuses = await _context.Statuses.AsNoTracking()
                .OrderBy(s => s.StatusId).ToListAsync();
            var statusDict = statuses.ToDictionary(s => s.StatusId, s => s.Title);

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .GroupJoin(_context.Users.AsNoTracking(),
                    n => n.UserId,
                    u => u.Id,
                    (n, users) => new { n, users })
                .SelectMany(x => x.users.DefaultIfEmpty(),
                    (x, u) => new NhaCungUngListItem
                    {
                        CungUngId = x.n.CungUngId,
                        FullName = x.n.FullName,
                        HinhDaiDien = x.n.HinhDaiDien,
                        Phone = x.n.Phone,
                        Email = x.n.Email,
                        NguoiDaiDien = x.n.NguoiDaiDien,
                        DiaChi = x.n.DiaChi,
                        IsActivated = x.n.IsActivated,
                        UserId = x.n.UserId,
                        OwnerUserName = u != null ? u.UserName : null,
                        StatusId = x.n.StatusId,
                        CreatedBy = x.n.CreatedBy,
                        Created = x.n.Created
                    })
                .ToListAsync();

            // Map status titles
            foreach (var item in items)
            {
                if (item.StatusId.HasValue && statusDict.TryGetValue(item.StatusId.Value, out var sTitle))
                    item.StatusTitle = sTitle;
            }

            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = totalPages;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Keyword = keyword;
            ViewBag.StatusId = statusId;
            ViewBag.IsActivated = isActivated;
            ViewBag.LinhVuc = linhVuc;
            ViewBag.CreatedBy = createdBy;
            ViewBag.SiteId = siteId;
            ViewBag.DichVu = dichVu;
            ViewBag.CreatedFrom = createdFrom?.ToString("yyyy-MM-dd");
            ViewBag.CreatedTo = createdTo?.ToString("yyyy-MM-dd");
            ViewBag.Statuses = statuses;
            ViewBag.LinhVucs = await _masterService.GetLinhVucAsync();
            ViewBag.DichVuList = await _masterService.GetDichVuAsync();
            ViewBag.CurrentSiteId = configSiteId;
            ViewBag.Sites = await _context.RootSites.AsNoTracking().OrderBy(s => s.SiteId).ToListAsync();

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return PartialView("_ListPartial", items);

            return View(items);
        }

        // ── EXPORT EXCEL ──
        [HttpGet]
        public async Task<IActionResult> ExportExcel(string? keyword, int? statusId, bool? isActivated,
            string? linhVuc, string? createdBy, int? siteId, string? dichVu,
            DateTime? createdFrom, DateTime? createdTo)
        {
            var configSiteId = GetSiteId();
            var lang = CmsLangHelper.Current(HttpContext);
            var query = _context.NhaCungUngs.AsNoTracking()
                .Where(n => (n.SiteId == null || n.SiteId == configSiteId)
                    && (n.LanguageId ?? 1) == lang);

            if (!string.IsNullOrWhiteSpace(keyword))
                query = query.Where(n => n.FullName != null && n.FullName.Contains(keyword));
            if (statusId.HasValue)
                query = query.Where(n => n.StatusId == statusId.Value);
            if (isActivated.HasValue)
                query = query.Where(n => n.IsActivated == isActivated.Value);
            if (!string.IsNullOrWhiteSpace(linhVuc))
                query = query.Where(n => n.LinhVucId != null && n.LinhVucId.Contains(linhVuc));
            if (!string.IsNullOrWhiteSpace(createdBy))
                query = query.Where(n => n.CreatedBy != null && n.CreatedBy.Contains(createdBy));
            if (siteId.HasValue)
                query = query.Where(n => n.SiteId == siteId.Value);
            if (!string.IsNullOrWhiteSpace(dichVu))
                query = query.Where(n => n.DichVu != null && n.DichVu.Contains(dichVu));
            if (createdFrom.HasValue)
                query = query.Where(n => n.Created >= createdFrom.Value);
            if (createdTo.HasValue)
                query = query.Where(n => n.Created <= createdTo.Value.AddDays(1));

            query = query.OrderByDescending(n => n.Created);

            var statuses = await _context.Statuses.AsNoTracking()
                .ToDictionaryAsync(s => s.StatusId, s => s.Title);

            var items = await query
                .GroupJoin(_context.Users.AsNoTracking(),
                    n => n.UserId,
                    u => u.Id,
                    (n, users) => new { n, users })
                .SelectMany(x => x.users.DefaultIfEmpty(),
                    (x, u) => new NhaCungUngListItem
                    {
                        CungUngId = x.n.CungUngId,
                        FullName = x.n.FullName,
                        Phone = x.n.Phone,
                        Email = x.n.Email,
                        NguoiDaiDien = x.n.NguoiDaiDien,
                        DiaChi = x.n.DiaChi,
                        IsActivated = x.n.IsActivated,
                        UserId = x.n.UserId,
                        OwnerUserName = u != null ? u.UserName : null,
                        StatusId = x.n.StatusId,
                        CreatedBy = x.n.CreatedBy,
                        Created = x.n.Created
                    })
                .ToListAsync();

            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            foreach (var item in items)
            {
                if (item.StatusId.HasValue && statuses.TryGetValue(item.StatusId.Value, out var t))
                    item.StatusTitle = t;
                var slug = ProductController.MakeURLFriendly(item.FullName);
                item.PublicUrl = lang == 2
                    ? $"{baseUrl}/en/suppliers/{slug}-{item.CungUngId}"
                    : $"{baseUrl}/nha-cung-ung/{slug}-{item.CungUngId}";
            }

            return _excelExport.Export(items, $"NhaCungUng_{DateTime.Now:yyyyMMdd}");
        }

        // ── CREATE GET ──
        public async Task<IActionResult> Create(int? fromId)
        {
            // fromId: tạo bản EN nhập tay từ 1 nhà cung ứng VI (fallback khi không có key)
            var src = fromId.HasValue
                ? await _context.NhaCungUngs.AsNoTracking().FirstOrDefaultAsync(x => x.CungUngId == fromId.Value)
                : null;

            NhaCungUngFormVm vm;
            if (src != null)
            {
                vm = MapToVm(src);
                vm.CungUngId = 0;
                vm.LanguageId = 2;
                vm.OriginalId = fromId;
                vm.QueryString = null;
                TechExchangeApp.Helpers.CmsLangHelper.Set(HttpContext, 2);
            }
            else
            {
                vm = new NhaCungUngFormVm
                {
                    LanguageId = TechExchangeApp.Helpers.CmsLangHelper.Current(HttpContext),
                    Domain = GetDomain(),
                    SiteId = GetSiteId(),
                    StatusId = 1,
                    IsActivated = false
                };
            }
            ViewData["Title"] = src != null ? "Nhập bản tiếng Anh (dịch tay)" : "Thêm nhà cung ứng";
            await LoadFormSelectListsAsync();
            return View(vm);
        }

        // ── CREATE POST ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(NhaCungUngFormVm vm)
        {
            ValidateForm(vm);

            if (!ModelState.IsValid)
            {
                await LoadFormSelectListsAsync();
                return View(vm);
            }

            var entity = MapToEntity(vm);
            entity.Created = DateTime.Now;
            entity.CreatedBy = User.Identity?.Name;

            if ((entity.LanguageId ?? 1) == 2 && entity.OriginalId.HasValue)
            {
                var source = await _context.NhaCungUngs.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.CungUngId == entity.OriginalId.Value);
                if (source != null)
                {
                    entity.EnStale = false;
                    entity.SourceHash = TranslationHashHelper.HashOf(source.ChucNangChinh, source.DichVu, source.SanPham, source.ChungNhan);
                }
            }

            _context.NhaCungUngs.Add(entity);
            await _context.SaveChangesAsync();

            await TechExchangeApp.Services.SearchIndexSync.SyncSupplierAsync(_context, HttpContext, entity.CungUngId);
            await WriteLog(1, $"Create NhaCungUng: {vm.FullName} (ID={entity.CungUngId})");

            TempData["Success"] = "Đã tạo nhà cung ứng thành công.";
            return RedirectToAction(nameof(Index));
        }

        // ── EDIT GET ──
        public async Task<IActionResult> Edit(int id)
        {
            var entity = await _context.NhaCungUngs.FindAsync(id);
            if (entity == null) return NotFound();

            var vm = MapToVm(entity);
            await LoadFormSelectListsAsync();
            return View(vm);
        }

        // ── EDIT POST ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(NhaCungUngFormVm vm)
        {
            ValidateForm(vm);

            if (!ModelState.IsValid)
            {
                await LoadFormSelectListsAsync();
                return View(vm);
            }

            var entity = await _context.NhaCungUngs.FindAsync(vm.CungUngId);
            if (entity == null) return NotFound();

            entity.FullName = vm.FullName;
            entity.QueryString = vm.QueryString;
            entity.HinhDaiDien = vm.HinhDaiDien;
            entity.DiaChi = vm.DiaChi;
            entity.Phone = vm.Phone;
            entity.Email = vm.Email;
            entity.Fax = vm.Fax;
            entity.Website = vm.Website;
            entity.NguoiDaiDien = vm.NguoiDaiDien;
            entity.ChucVu = vm.ChucVu;
            entity.LinhVucId = vm.LinhVucId;
            entity.ChucNangChinh = vm.ChucNangChinh;
            entity.DichVu = vm.DichVu;
            entity.SanPham = vm.SanPham;
            entity.IsActivated = vm.IsActivated;
            entity.StatusId = vm.StatusId;
            entity.Rating = vm.Rating;
            entity.ParentId = vm.ParentId;
            entity.LanguageId = vm.LanguageId;
            entity.OriginalId = vm.OriginalId;
            entity.Keywords = vm.Keywords;
            entity.SiteId = vm.SiteId;
            entity.TenVietTat = vm.TenVietTat;
            entity.LoaiHinhToChuc = vm.LoaiHinhToChuc;
            entity.MaSoThue = vm.MaSoThue;
            entity.Logo = vm.Logo;
            entity.VideoUrl = vm.VideoUrl;
            entity.ChungNhan = vm.ChungNhan;
            entity.SoTaiKhoan = vm.SoTaiKhoan;
            entity.TenNganHang = vm.TenNganHang;
            entity.ChuTaiKhoan = vm.ChuTaiKhoan;
            entity.Modified = DateTime.Now;
            entity.Modifier = User.Identity?.Name;

            if ((entity.LanguageId ?? 1) == 1)
            {
                var sourceHash = TranslationHashHelper.HashOf(entity.ChucNangChinh, entity.DichVu, entity.SanPham, entity.ChungNhan);
                var enItems = await _context.NhaCungUngs
                    .Where(x => x.OriginalId == entity.CungUngId && x.LanguageId == 2)
                    .ToListAsync();
                foreach (var en in enItems)
                    if (!string.Equals(en.SourceHash, sourceHash, StringComparison.OrdinalIgnoreCase))
                        en.EnStale = true;
            }

            await _context.SaveChangesAsync();

            await TechExchangeApp.Services.SearchIndexSync.SyncSupplierAsync(_context, HttpContext, entity.CungUngId);
            await WriteLog(2, $"Update NhaCungUng: {vm.FullName} (ID={vm.CungUngId})");

            TempData["Success"] = "Đã cập nhật nhà cung ứng thành công.";
            return RedirectToAction(nameof(Index));
        }

        // ── DELETE ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await _context.NhaCungUngs.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy nhà cung ứng." });

            if (entity.IsActivated == true)
                return Json(new { success = false, message = "Không thể xóa nhà cung ứng đang kích hoạt." });

            _context.NhaCungUngs.Remove(entity);
            await _context.SaveChangesAsync();

            await TechExchangeApp.Services.SearchIndexSync.SyncSupplierAsync(_context, HttpContext, id);
            await WriteLog(3, $"Delete NhaCungUng: {entity.FullName} (ID={id})");

            return Json(new { success = true, message = "Đã xóa nhà cung ứng #" + id });
        }

        // ── SEARCH USERS (for Change Owner modal) ──
        [HttpGet]
        public async Task<IActionResult> SearchUsers(string? keyword, int page = 1, int pageSize = 20)
        {
            var query = _context.Users.AsNoTracking()
                .Where(u => u.IsActivated == true);

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim();
                query = query.Where(u =>
                    (u.UserName != null && u.UserName.Contains(kw)) ||
                    (u.FullName != null && u.FullName.Contains(kw)) ||
                    (u.Email != null && u.Email.Contains(kw)));
            }

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(u => u.UserName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(u => new
                {
                    u.Id,
                    u.UserName,
                    u.FullName,
                    u.Email
                })
                .ToListAsync();

            return Json(new { totalCount, items });
        }

        // ── CHANGE OWNER ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangeOwner(int id, int? userId)
        {
            var entity = await _context.NhaCungUngs.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy nhà cung ứng." });

            var oldUserId = entity.UserId;
            entity.UserId = userId;
            entity.Modified = DateTime.Now;
            entity.Modifier = User.Identity?.Name;

            await _context.SaveChangesAsync();

            var newUserName = "(trống)";
            if (userId.HasValue)
            {
                var user = await _context.Users.AsNoTracking()
                    .Where(u => u.Id == userId.Value)
                    .Select(u => u.UserName)
                    .FirstOrDefaultAsync();
                newUserName = user ?? userId.Value.ToString();
            }

            await WriteLog(2, $"ChangeOwner NhaCungUng #{id}: UserId {oldUserId} → {userId} ({newUserName})");

            return Json(new { success = true, message = $"Đã đổi chủ sở hữu thành: {newUserName}" });
        }

        [HttpGet]
        public async Task<IActionResult> QuickConfig(int id)
        {
            var entity = await _context.NhaCungUngs.FindAsync(id);
            if (entity == null)
                return NotFound("Không tìm thấy bản ghi.");

            ViewBag.ItemId = entity.CungUngId;
            ViewBag.ItemName = entity.FullName ?? "(Chưa có tên)";
            ViewBag.StatusId = entity.StatusId;
            ViewBag.IsActivated = entity.IsActivated ?? false;
            ViewBag.Statuses = await _context.Statuses.AsNoTracking()
                .OrderBy(s => s.StatusId)
                .Select(s => new { s.StatusId, s.Title })
                .ToListAsync();

            return PartialView("_QuickConfigPartial");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickConfig(int id, int? statusId, bool isActivated, string? lyDoTraVe)
        {
            if (statusId == 4 && string.IsNullOrWhiteSpace(lyDoTraVe))
                return Json(new { success = false, message = "Vui lòng nhập lý do trả về." });

            var entity = await _context.NhaCungUngs.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy bản ghi." });

            if (statusId.HasValue)
            {
                var statusExists = await _context.Statuses.AsNoTracking()
                    .AnyAsync(s => s.StatusId == statusId.Value);
                if (!statusExists)
                    return Json(new { success = false, message = "Trạng thái không hợp lệ." });
            }

            entity.StatusId = statusId;
            entity.IsActivated = isActivated;
            entity.Modified = DateTime.Now;
            entity.Modifier = User.Identity?.Name;

            await _context.SaveChangesAsync();

            var statusTitle = statusId.HasValue
                ? await _context.Statuses.AsNoTracking()
                    .Where(s => s.StatusId == statusId.Value)
                    .Select(s => s.Title)
                    .FirstOrDefaultAsync() ?? ""
                : "(trống)";

            var reasonText = statusId == 4 ? $", Lý do: {lyDoTraVe!.Trim()}" : "";
            await TechExchangeApp.Services.SearchIndexSync.SyncSupplierAsync(_context, HttpContext, id);
            await WriteLog(2, $"QuickConfig NhaCungUng #{id}: Status={statusTitle}, IsActivated={isActivated}{reasonText}");

            if (statusId == 4 && entity.UserId.HasValue)
                await HttpContext.RequestServices.GetRequiredService<TechExchangeApp.Services.INotificationQueueService>()
                    .QueueAsync(entity.UserId.Value, null, "Hồ sơ nhà cung ứng bị trả về",
                        $"Hồ sơ '{entity.FullName}' bị trả về. Lý do: {lyDoTraVe!.Trim()}");

            return Json(new { success = true, message = "Đã cập nhật cấu hình." });
        }

        // ── HELPERS ──
        private void ValidateForm(NhaCungUngFormVm vm)
        {
            if (string.IsNullOrWhiteSpace(vm.FullName)) ModelState.AddModelError("FullName", "Tên đơn vị là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.LoaiHinhToChuc)) ModelState.AddModelError("LoaiHinhToChuc", "Loại hình tổ chức là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.DiaChi)) ModelState.AddModelError("DiaChi", "Địa chỉ là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.Phone)) ModelState.AddModelError("Phone", "Điện thoại là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.Email)) ModelState.AddModelError("Email", "Email chính là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.NguoiDaiDien)) ModelState.AddModelError("NguoiDaiDien", "Người đại diện pháp luật là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.ChucVu)) ModelState.AddModelError("ChucVu", "Chức vụ là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.LinhVucId)) ModelState.AddModelError("LinhVucId", "Lĩnh vực hoạt động chính là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.ChucNangChinh)) ModelState.AddModelError("ChucNangChinh", "Chức năng nhiệm vụ / Giá trị cốt lõi là bắt buộc.");
            if (string.IsNullOrWhiteSpace(vm.DichVu)) ModelState.AddModelError("DichVu", "Dịch vụ khoa học và công nghệ là bắt buộc.");
        }

        private async Task LoadFormSelectListsAsync()
        {
            var statuses = await _context.Statuses.AsNoTracking()
                .OrderBy(s => s.StatusId).ToListAsync();
            ViewBag.Statuses = new SelectList(statuses, "StatusId", "Title");

            var linhVucItems = await _masterService.GetLinhVucAsync();
            ViewBag.LinhVucList = linhVucItems
                .Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.Title })
                .ToList();

            var dichVuItems = await _masterService.GetDichVuAsync();
            ViewBag.DichVuList = dichVuItems
                .Select(x => new SelectListItem { Value = x.Id.ToString(), Text = x.Title })
                .ToList();
        }

        private NhaCungUng MapToEntity(NhaCungUngFormVm vm) => new()
        {
            FullName = vm.FullName,
            QueryString = vm.QueryString,
            HinhDaiDien = vm.HinhDaiDien,
            DiaChi = vm.DiaChi,
            Phone = vm.Phone,
            Email = vm.Email,
            Fax = vm.Fax,
            Website = vm.Website,
            NguoiDaiDien = vm.NguoiDaiDien,
            ChucVu = vm.ChucVu,
            LinhVucId = vm.LinhVucId,
            ChucNangChinh = vm.ChucNangChinh,
            DichVu = vm.DichVu,
            SanPham = vm.SanPham,
            IsActivated = vm.IsActivated,
            StatusId = vm.StatusId,
            Rating = vm.Rating,
            ParentId = vm.ParentId,
            LanguageId = vm.LanguageId,
            OriginalId = vm.OriginalId,
            Keywords = vm.Keywords,
            Domain = vm.Domain,
            SiteId = vm.SiteId,
            TenVietTat = vm.TenVietTat,
            LoaiHinhToChuc = vm.LoaiHinhToChuc,
            MaSoThue = vm.MaSoThue,
            Logo = vm.Logo,
            VideoUrl = vm.VideoUrl,
            ChungNhan = vm.ChungNhan,
            SoTaiKhoan = vm.SoTaiKhoan,
            TenNganHang = vm.TenNganHang,
            ChuTaiKhoan = vm.ChuTaiKhoan
        };

        private NhaCungUngFormVm MapToVm(NhaCungUng e) => new()
        {
            CungUngId = e.CungUngId,
            OriginalId = e.OriginalId,
            FullName = e.FullName,
            QueryString = e.QueryString,
            HinhDaiDien = e.HinhDaiDien,
            DiaChi = e.DiaChi,
            Phone = e.Phone,
            Email = e.Email,
            Fax = e.Fax,
            Website = e.Website,
            NguoiDaiDien = e.NguoiDaiDien,
            ChucVu = e.ChucVu,
            LinhVucId = e.LinhVucId,
            ChucNangChinh = e.ChucNangChinh,
            DichVu = e.DichVu,
            SanPham = e.SanPham,
            IsActivated = e.IsActivated ?? false,
            StatusId = e.StatusId,
            Rating = e.Rating,
            ParentId = e.ParentId,
            LanguageId = e.LanguageId,
            Keywords = e.Keywords,
            Domain = e.Domain,
            SiteId = e.SiteId,
            CreatedBy = e.CreatedBy,
            Created = e.Created,
            TenVietTat = e.TenVietTat,
            LoaiHinhToChuc = e.LoaiHinhToChuc,
            MaSoThue = e.MaSoThue,
            Logo = e.Logo,
            VideoUrl = e.VideoUrl,
            ChungNhan = e.ChungNhan,
            SoTaiKhoan = e.SoTaiKhoan,
            TenNganHang = e.TenNganHang,
            ChuTaiKhoan = e.ChuTaiKhoan
        };
    }
}
