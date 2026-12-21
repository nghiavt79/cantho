using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    /// <summary>Danh mục Xuất xứ dùng cho ô chọn xuất xứ của sản phẩm.</summary>
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class XuatXuAdminController : Controller
    {
        private readonly AppDbContext _context;
        private readonly ICntbMasterService _masterService;
        private readonly IConfiguration _configuration;
        private const string LogFunctionName = "XuatXuAdmin";
        private static readonly string[] LogFunctionAliases = { "XuatXu" };

        public XuatXuAdminController(AppDbContext context, ICntbMasterService masterService, IConfiguration configuration)
        {
            _context = context;
            _masterService = masterService;
            _configuration = configuration;
        }

        private int GetSiteId() => int.TryParse(_configuration["AppSettings:SiteId"], out var id) ? id : 1;
        private Task WriteLog(int eventId, string content) =>
            CmsLogHelper.WriteLogAsync(_context, HttpContext, GetSiteId(), LogFunctionName, LogFunctionAliases, eventId, content);

        [HttpGet]
        public async Task<IActionResult> Index(string? keyword)
        {
            keyword = keyword?.Trim();
            var query = _context.XuatXus.AsNoTracking();
            if (!string.IsNullOrEmpty(keyword))
                query = query.Where(x => (x.Title != null && x.Title.Contains(keyword))
                    || (x.Description != null && x.Description.Contains(keyword)));

            var rows = await query.OrderBy(x => x.Title)
                .Select(x => new XuatXuRow
                {
                    Id = x.Id,
                    Title = x.Title ?? "",
                    EnglishName = x.Description,
                    ProductCount = _context.SanPhamCNTBs.Count(p => p.XuatXuId == x.Id)
                }).ToListAsync();

            ViewBag.Keyword = keyword;
            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(int id, string? title, string? englishName)
        {
            title = title?.Trim();
            englishName = string.IsNullOrWhiteSpace(englishName) ? null : englishName.Trim();
            if (string.IsNullOrEmpty(title)) return Json(new { success = false, message = "Nhập tên xuất xứ." });
            if (title.Length > 200 || englishName?.Length > 200) return Json(new { success = false, message = "Tên không được dài quá 200 ký tự." });
            // Một số tên có sẵn dính khoảng trắng đặc biệt (U+00A0) ở đầu nên phải bỏ đi khi so trùng
            if (await _context.XuatXus.AnyAsync(x => x.Id != id && x.Title != null && x.Title.Replace("\u00a0", "") == title))
                return Json(new { success = false, message = $"Xuất xứ \"{title}\" đã có trong danh mục." });

            if (id > 0)
            {
                var item = await _context.XuatXus.FindAsync(id);
                if (item == null) return Json(new { success = false, message = "Không tìm thấy xuất xứ, có thể đã bị xóa." });
                var old = $"'{item.Title}' / '{item.Description}'";
                item.Title = title;
                item.Description = englishName;
                await _context.SaveChangesAsync();
                _masterService.ClearXuatXuCache();
                await WriteLog(2, $"Sửa xuất xứ #{id}: {old} -> '{title}' / '{englishName}'");
            }
            else
            {
                var item = new XuatXu { Title = title, Description = englishName, LanguageId = 1, ParentId = 0, SiteId = GetSiteId() };
                _context.XuatXus.Add(item);
                await _context.SaveChangesAsync();
                item.Code = item.Id.ToString("D5"); // cùng kiểu mã với dữ liệu sẵn có
                await _context.SaveChangesAsync();
                _masterService.ClearXuatXuCache();
                await WriteLog(1, $"Thêm xuất xứ #{item.Id} '{title}'");
            }
            return Json(new { success = true });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var item = await _context.XuatXus.FindAsync(id);
            if (item == null) return Json(new { success = false, message = "Không tìm thấy xuất xứ, có thể đã bị xóa." });
            var used = await _context.SanPhamCNTBs.CountAsync(p => p.XuatXuId == id);
            if (used > 0) return Json(new { success = false, message = $"Không xóa được: đang có {used} sản phẩm dùng xuất xứ này." });

            _context.XuatXus.Remove(item);
            await _context.SaveChangesAsync();
            _masterService.ClearXuatXuCache();
            await WriteLog(3, $"Xóa xuất xứ #{id} '{item.Title}'");
            return Json(new { success = true });
        }
    }

    public class XuatXuRow
    {
        public int Id { get; set; }
        public string Title { get; set; } = "";
        public string? EnglishName { get; set; }
        public int ProductCount { get; set; }
    }
}
