using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Areas.Cms.Models;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class LogAdminController : Controller
    {
        private readonly AppDbContext _context;

        public LogAdminController(AppDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index(
            string? keyword, int? functionId, int? eventId, string? userName, string? clientIP,
            int? siteId, DateTime? fromDate, DateTime? toDate, int page = 1, int pageSize = 20)
        {
            if (!new[] { 10, 20, 50, 100 }.Contains(pageSize))
                pageSize = 20;

            var query =
                from log in _context.Logs.AsNoTracking()
                join function in _context.SysFunctions.AsNoTracking()
                    on log.FunctionID equals function.FunctionId into functionJoin
                from function in functionJoin.DefaultIfEmpty()
                select new LogListItemVm
                {
                    LogID = log.LogID,
                    FunctionID = log.FunctionID,
                    FunctionName = function != null ? function.FunctionName : null,
                    ActTime = log.ActTime,
                    EventID = log.EventID,
                    Content = log.Content,
                    ClientIP = log.ClientIP,
                    UserName = log.UserName,
                    Domain = log.Domain,
                    LanguageId = log.LanguageId,
                    SiteId = log.SiteId
                };

            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var kw = keyword.Trim().ToLower();
                query = query.Where(l =>
                    l.LogID.ToString().Contains(kw) ||
                    (l.Content != null && l.Content.ToLower().Contains(kw)) ||
                    (l.FunctionName != null && l.FunctionName.ToLower().Contains(kw)) ||
                    (l.Domain != null && l.Domain.ToLower().Contains(kw)));
            }

            if (functionId.HasValue)
                query = query.Where(l => l.FunctionID == functionId.Value);
            if (eventId.HasValue)
                query = query.Where(l => l.EventID == eventId.Value);
            if (!string.IsNullOrWhiteSpace(userName))
            {
                var user = userName.Trim().ToLower();
                query = query.Where(l => l.UserName != null && l.UserName.ToLower().Contains(user));
            }
            if (!string.IsNullOrWhiteSpace(clientIP))
            {
                var ip = clientIP.Trim();
                query = query.Where(l => l.ClientIP != null && l.ClientIP.Contains(ip));
            }
            if (siteId.HasValue)
                query = query.Where(l => l.SiteId == siteId.Value);
            if (fromDate.HasValue)
                query = query.Where(l => l.ActTime >= fromDate.Value.Date);
            if (toDate.HasValue)
            {
                var endDate = toDate.Value.Date.AddDays(1);
                query = query.Where(l => l.ActTime < endDate);
            }

            query = query.OrderByDescending(l => l.ActTime).ThenByDescending(l => l.LogID);

            var totalCount = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            page = Math.Clamp(page, 1, Math.Max(1, totalPages));

            var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
            foreach (var item in items)
                item.EventName = GetEventName(item.EventID);

            ViewBag.TotalCount = totalCount;
            ViewBag.TotalPages = totalPages;
            ViewBag.Page = page;
            ViewBag.PageSize = pageSize;
            ViewBag.Keyword = keyword;
            ViewBag.FunctionId = functionId;
            ViewBag.EventId = eventId;
            ViewBag.UserName = userName;
            ViewBag.ClientIP = clientIP;
            ViewBag.SiteId = siteId;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.Functions = await _context.SysFunctions.AsNoTracking()
                .OrderBy(f => f.FunctionName)
                .Select(f => new { f.FunctionId, f.FunctionName })
                .ToListAsync();
            ViewBag.Sites = await _context.RootSites.AsNoTracking().OrderBy(s => s.SiteId).ToListAsync();

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return PartialView("_ListPartial", items);

            return View(items);
        }

        /// <summary>Nhật ký gửi email (bảng EmailLogs): tra lý do người dùng không nhận được thư.</summary>
        [HttpGet]
        public async Task<IActionResult> Email(
            [FromServices] ISystemParameterService parameters,
            string? keyword, string? source, int? status, int? projectId,
            DateTime? fromDate, DateTime? toDate, int page = 1)
        {
            const int pageSize = 50;
            ViewBag.Keyword = keyword;
            ViewBag.Source = source;
            ViewBag.Status = status;
            ViewBag.ProjectId = projectId;
            ViewBag.FromDate = fromDate?.ToString("yyyy-MM-dd");
            ViewBag.ToDate = toDate?.ToString("yyyy-MM-dd");
            ViewBag.EmailEnabled = await parameters.GetBoolAsync(ParameterKeys.NotificationEnableEmail, true);

            var items = new List<EmailLog>();
            var totalCount = 0;
            ViewBag.Sources = new List<string>();
            try
            {
                var query = _context.EmailLogs.AsNoTracking();
                if (!string.IsNullOrWhiteSpace(keyword))
                {
                    var kw = keyword.Trim();
                    query = query.Where(l => (l.ToEmail != null && l.ToEmail.Contains(kw))
                        || (l.Subject != null && l.Subject.Contains(kw))
                        || (l.Reason != null && l.Reason.Contains(kw))
                        || (l.Detail != null && l.Detail.Contains(kw)));
                }
                if (!string.IsNullOrWhiteSpace(source)) query = query.Where(l => l.Source == source);
                if (status.HasValue) query = query.Where(l => l.Status == status.Value);
                if (projectId.HasValue) query = query.Where(l => l.ProjectId == projectId.Value);
                if (fromDate.HasValue) query = query.Where(l => l.CreatedAt >= fromDate.Value.Date);
                if (toDate.HasValue)
                {
                    var endDate = toDate.Value.Date.AddDays(1);
                    query = query.Where(l => l.CreatedAt < endDate);
                }

                totalCount = await query.CountAsync();
                page = Math.Clamp(page, 1, Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize)));
                items = await query.OrderByDescending(l => l.Id)
                    .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
                ViewBag.Sources = await _context.EmailLogs.AsNoTracking()
                    .Select(l => l.Source).Distinct().OrderBy(s => s).ToListAsync();
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 208) // chưa có bảng
            {
                ViewBag.TableMissing = true;
            }

            ViewBag.TotalCount = totalCount;
            ViewBag.Page = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            return View(items);
        }

        private static string GetEventName(int? eventId)
        {
            return eventId switch
            {
                1 => "Thêm",
                2 => "Sửa",
                3 => "Xóa",
                4 => "Đăng nhập",
                5 => "Đăng xuất",
                6 => "Tải tệp",
                7 => "Đăng nhập không thành công",
                8 => "Từ chối thao tác",
                _ => eventId?.ToString() ?? ""
            };
        }
    }
}
