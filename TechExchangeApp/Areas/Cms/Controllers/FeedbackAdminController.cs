using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    // ── DTOs ──
    public class FeedbackListItem
    {
        public int Id { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? Title { get; set; }
        public string? Content { get; set; }
        public int? StatusId { get; set; }
        public string? StatusTitle { get; set; }
        public DateTime? Created { get; set; }
        public int? SiteId { get; set; }
        public string? NoiDungPhanHoi { get; set; }
        public DateTime? Modified { get; set; }
        public string? Modifier { get; set; }
        public bool DaPhanHoi => StatusId == FeedbackAdminController.StatusDaPhanHoi;
    }

    // ── Controller ──
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class FeedbackAdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;
        private const string LogFunctionName = "Feedback";

        // Trạng thái riêng của trang Phản hồi: 3 = Đã phản hồi; còn lại (2 lúc mới gửi, dữ liệu cũ 1/4) = Chờ phản hồi.
        public const int StatusChoPhanHoi = 2;
        public const int StatusDaPhanHoi = 3;
        public static readonly (int Id, string Title)[] FeedbackStatuses =
        {
            (StatusChoPhanHoi, "Chờ phản hồi"),
            (StatusDaPhanHoi, "Đã phản hồi")
        };
        private static readonly string[] LogFunctionAliases = { "Phản hồi" };

        public FeedbackAdminController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        private int GetSiteId() =>
            int.TryParse(_configuration["AppSettings:SiteId"], out var id) ? id : 1;

        private async Task WriteLog(int eventId, string content)
        {
            await CmsLogHelper.WriteLogAsync(_context, HttpContext, GetSiteId(),
                LogFunctionName, LogFunctionAliases, eventId, content);
        }

        // ── INDEX ──
        public async Task<IActionResult> Index(
            string? keyword, int? statusId, int? siteId,
            DateTime? createdFrom, DateTime? createdTo,
            string? sortBy, string? sortDir,
            int page = 1, int pageSize = 30)
        {
            var configSiteId = GetSiteId();

            var query = _context.Feedbacks.AsNoTracking()
                .Where(f => f.SiteId == null || f.SiteId == configSiteId);

            // Filters
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(f =>
                    (f.FullName != null && f.FullName.ToLower().Contains(kw)) ||
                    (f.Email != null && f.Email.ToLower().Contains(kw)) ||
                    (f.Phone != null && f.Phone.Contains(kw)) ||
                    (f.Title != null && f.Title.ToLower().Contains(kw)) ||
                    (f.Content != null && f.Content.ToLower().Contains(kw)));
            }
            if (statusId == StatusDaPhanHoi)
                query = query.Where(f => f.StatusId == StatusDaPhanHoi);
            else if (statusId.HasValue)
                query = query.Where(f => f.StatusId == null || f.StatusId != StatusDaPhanHoi);
            if (siteId.HasValue)
                query = query.Where(f => f.SiteId == siteId.Value);
            if (createdFrom.HasValue)
                query = query.Where(f => f.Created >= createdFrom.Value);
            if (createdTo.HasValue)
                query = query.Where(f => f.Created <= createdTo.Value.AddDays(1));

            // Sort
            query = sortBy?.ToLower() switch
            {
                "fullname" => sortDir == "desc" ? query.OrderByDescending(f => f.FullName) : query.OrderBy(f => f.FullName),
                "email" => sortDir == "desc" ? query.OrderByDescending(f => f.Email) : query.OrderBy(f => f.Email),
                "title" => sortDir == "desc" ? query.OrderByDescending(f => f.Title) : query.OrderBy(f => f.Title),
                "created" => sortDir == "desc" ? query.OrderByDescending(f => f.Created) : query.OrderBy(f => f.Created),
                _ => query.OrderByDescending(f => f.Created)
            };

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Clamp(page, 1, Math.Max(1, totalPages));

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(f => new FeedbackListItem
                {
                    Id = f.Id,
                    FullName = f.FullName,
                    Email = f.Email,
                    Phone = f.Phone,
                    Address = f.Address,
                    Title = f.Title,
                    Content = f.Content,
                    StatusId = f.StatusId,
                    Created = f.Created,
                    SiteId = f.SiteId,
                    NoiDungPhanHoi = f.NoiDungPhanHoi,
                    Modified = f.Modified,
                    Modifier = f.Modifier
                })
                .ToListAsync();

            foreach (var item in items)
                item.StatusTitle = item.DaPhanHoi ? "Đã phản hồi" : "Chờ phản hồi";

            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = totalPages;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Keyword = keyword;
            ViewBag.StatusId = statusId;
            ViewBag.CreatedFrom = createdFrom?.ToString("yyyy-MM-dd");
            ViewBag.CreatedTo = createdTo?.ToString("yyyy-MM-dd");
            ViewBag.Statuses = FeedbackStatuses;
            ViewBag.SortBy = sortBy;
            ViewBag.SortDir = sortDir;
            ViewBag.SiteId = siteId;
            ViewBag.CurrentSiteId = configSiteId;
            ViewBag.Sites = await _context.RootSites.AsNoTracking().OrderBy(s => s.SiteId).ToListAsync();

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return PartialView("_ListPartial", items);

            return View(items);
        }

        // ── DELETE ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var entity = await _context.Feedbacks.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy phản hồi." });

            _context.Feedbacks.Remove(entity);
            await _context.SaveChangesAsync();

            await WriteLog(3, $"Delete Feedback: ID={id}, From={entity.FullName}");

            return Json(new { success = true, message = "Đã xóa phản hồi #" + id });
        }

        // ── UPDATE STATUS ──
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, int statusId)
        {
            if (statusId != StatusChoPhanHoi && statusId != StatusDaPhanHoi)
                return Json(new { success = false, message = "Trạng thái không hợp lệ." });

            var entity = await _context.Feedbacks.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy phản hồi." });

            entity.StatusId = statusId;
            entity.Modified = DateTime.Now;
            entity.Modifier = User.Identity?.Name;
            await _context.SaveChangesAsync();

            var statusTitle = statusId == StatusDaPhanHoi ? "Đã phản hồi" : "Chờ phản hồi";

            await WriteLog(2, $"UpdateStatus Feedback: ID={id} -> {statusTitle}");

            return Json(new { success = true, message = $"Đã cập nhật trạng thái thành \"{statusTitle}\"" });
        }

        // ── LƯU NỘI DUNG ĐÃ PHẢN HỒI ──
        /// <summary>Ghi nội dung Trung tâm đã phản hồi (ghi chú nội bộ) và chuyển trạng thái sang Đã phản hồi.</summary>
        [HttpPost, ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveReply(int id, string? noiDungPhanHoi)
        {
            noiDungPhanHoi = noiDungPhanHoi?.Trim();
            if (string.IsNullOrEmpty(noiDungPhanHoi))
                return Json(new { success = false, message = "Vui lòng nhập nội dung đã phản hồi." });
            if (noiDungPhanHoi.Length > 4000)
                return Json(new { success = false, message = "Nội dung đã phản hồi tối đa 4000 ký tự." });

            var entity = await _context.Feedbacks.FindAsync(id);
            if (entity == null)
                return Json(new { success = false, message = "Không tìm thấy phản hồi." });

            entity.NoiDungPhanHoi = noiDungPhanHoi;
            entity.StatusId = StatusDaPhanHoi;
            entity.Modified = DateTime.Now;
            entity.Modifier = User.Identity?.Name;
            await _context.SaveChangesAsync();

            await WriteLog(2, $"SaveReply Feedback: ID={id} -> Đã phản hồi");

            return Json(new { success = true, message = "Đã lưu nội dung phản hồi, trạng thái: Đã phản hồi." });
        }
    }
}
