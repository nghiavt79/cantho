using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;

namespace TechExchangeApp.Areas.Cms.Controllers
{
    /// <summary>
    /// Chuông báo trên thanh đầu CMS: đếm các tin đang chờ admin duyệt / xử lý
    /// (phản hồi buổi làm việc 11/12/2026). Layout gọi Pending khi mở trang và mỗi phút một lần.
    /// </summary>
    [Area("Cms")]
    [Authorize(Policy = "CmsAccess")]
    public class CmsNotificationsController : Controller
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public CmsNotificationsController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        private int GetSiteId() =>
            int.TryParse(_configuration["AppSettings:SiteId"], out var id) ? id : 1;

        // Trạng thái chung (bảng Status): 1 = mới gửi, chờ duyệt; 2 = sửa lại, chờ duyệt lại; 3 = đã duyệt (xuất bản).
        private const int ChoDuyet = 1, ChoDuyetLai = 2;

        private static readonly (int Type, string Action, string Label)[] ProductTypes =
        {
            (1, "CongNghe", "Công nghệ"),
            (2, "ThietBi", "Thiết bị"),
            (3, "SanPhamTriTue", "Sản phẩm trí tuệ"),
            (4, "Ocop", "Sản phẩm OCOP"),
        };

        public record PendingItem(string Label, int Count, string Icon, string? Url);

        [HttpGet]
        public async Task<IActionResult> Pending()
        {
            var site = GetSiteId();
            var items = new List<PendingItem>();

            void Add(string label, int count, string icon, string? url)
            {
                if (count > 0) items.Add(new PendingItem(label, count, icon, url));
            }

            // 1. Người dùng Chat AI để lại thông tin, cần người của Trung tâm liên hệ
            var feedback = _context.Feedbacks.AsNoTracking()
                .Where(f => (f.SiteId == null || f.SiteId == site)
                         && (f.StatusId == null || f.StatusId != FeedbackAdminController.StatusDaPhanHoi));
            var feedbackUrl = Url.Action("Index", "FeedbackAdmin", new { area = "Cms", statusId = FeedbackAdminController.StatusChoPhanHoi });
            Add("Chat AI cần Trung tâm liên hệ", await feedback.CountAsync(f => f.Creator == "AIChat"), "bi-robot", feedbackUrl);
            Add("Liên hệ, góp ý chưa phản hồi", await feedback.CountAsync(f => f.Creator == null || f.Creator != "AIChat"), "bi-envelope", feedbackUrl);

            // 2. Yêu cầu Sàn hỗ trợ trong hồ sơ giao dịch (chưa ai nhận)
            Add("Yêu cầu Sàn hỗ trợ mới",
                await _context.SupportRequests.AsNoTracking().CountAsync(r => r.Status == (int)SupportRequestStatus.New),
                "bi-headset", Url.Action("Index", "SupportRequestsAdmin", new { area = "Cms", status = (int)SupportRequestStatus.New }));

            // 3. Nhà cung ứng, nhà tư vấn đăng ký / sửa hồ sơ chờ duyệt
            var ncu = _context.NhaCungUngs.AsNoTracking()
                .Where(n => (n.SiteId == null || n.SiteId == site) && (n.LanguageId ?? 1) == 1);
            Add("Nhà cung ứng đăng ký mới chờ duyệt", await ncu.CountAsync(n => n.StatusId == ChoDuyet), "bi-building",
                Url.Action("Index", "NhaCungUngAdmin", new { area = "Cms", statusId = ChoDuyet }));
            Add("Nhà cung ứng sửa hồ sơ chờ duyệt lại", await ncu.CountAsync(n => n.StatusId == ChoDuyetLai), "bi-building",
                Url.Action("Index", "NhaCungUngAdmin", new { area = "Cms", statusId = ChoDuyetLai }));

            var ntv = _context.NhaTuVans.AsNoTracking()
                .Where(n => (n.SiteId == null || n.SiteId == site) && (n.LanguageId ?? 1) == 1);
            Add("Nhà tư vấn đăng ký mới chờ duyệt", await ntv.CountAsync(n => n.StatusId == ChoDuyet), "bi-person-badge",
                Url.Action("Index", "NhaTuVanAdmin", new { area = "Cms", statusId = ChoDuyet }));
            Add("Nhà tư vấn sửa hồ sơ chờ duyệt lại", await ntv.CountAsync(n => n.StatusId == ChoDuyetLai), "bi-person-badge",
                Url.Action("Index", "NhaTuVanAdmin", new { area = "Cms", statusId = ChoDuyetLai }));

            // 4. Sản phẩm người bán đăng / sửa chờ duyệt, theo từng loại
            var productCounts = await _context.SanPhamCNTBs.AsNoTracking()
                .Where(p => p.LanguageId == 1 && (p.SiteId == null || p.SiteId == site)
                         && (p.StatusId == ChoDuyet || p.StatusId == ChoDuyetLai))
                .GroupBy(p => new { p.ProductType, p.StatusId })
                .Select(g => new { g.Key.ProductType, g.Key.StatusId, Count = g.Count() })
                .ToListAsync();
            foreach (var (type, action, label) in ProductTypes)
            {
                foreach (var status in new[] { ChoDuyet, ChoDuyetLai })
                {
                    var count = productCounts.Where(c => c.ProductType == type && c.StatusId == status).Sum(c => c.Count);
                    Add(status == ChoDuyet ? $"{label} đăng mới chờ duyệt" : $"{label} sửa, chờ duyệt lại", count, "bi-box-seam",
                        Url.Action(action, "SanPhamCNTB", new { area = "Cms", statusId = status }));
                }
            }

            // 5. Phiếu yêu cầu nhu cầu công nghệ người dùng gửi
            var phieu = _context.PhieuYeuCauCNTBs.AsNoTracking()
                .Where(p => (p.SiteId == null || p.SiteId == site) && (p.LanguageId ?? 1) == 1);
            Add("Phiếu nhu cầu công nghệ chờ duyệt", await phieu.CountAsync(p => p.StatusId == ChoDuyet || p.StatusId == ChoDuyetLai),
                "bi-clipboard-check", Url.Action("Index", "PhieuYeuCauCNTBAdmin", new { area = "Cms" }));

            // 6. Đăng ký gian hàng sự kiện, cảnh báo sản phẩm
            Add("Đăng ký gian hàng sự kiện chờ duyệt",
                await _context.EventBoothBookings.AsNoTracking().CountAsync(b => b.Status == EventBoothBookingStatuses.Pending),
                "bi-shop", Url.Action("Index", "EventsAdmin", new { area = "Cms" }));
            Add("Cảnh báo sản phẩm chưa xử lý", await ProductWarningsAdminController.CountOpenAsync(_context),
                "bi-exclamation-triangle", Url.Action("Index", "ProductWarningsAdmin", new { area = "Cms" }));

            return Json(new { total = items.Sum(i => i.Count), items });
        }
    }
}
