using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using TechExchangeApp.Data;

namespace TechExchangeApp.Controllers
{
    /// <summary>
    /// L13 (phản hồi đào tạo 01/12/2026): /robots.txt và /sitemap.xml cho công cụ tìm kiếm.
    /// Sitemap gồm trang chính và trang chi tiết đang công khai (tiếng Việt), lưu đệm 1 giờ.
    /// </summary>
    public class SeoController : Controller
    {
        private static readonly int[] NewsMenuIds = { 44, 72, 83, 46 };
        private readonly AppDbContext _context;
        private readonly IMemoryCache _cache;

        public SeoController(AppDbContext context, IMemoryCache cache)
        {
            _context = context;
            _cache = cache;
        }

        [HttpGet("robots.txt")]
        public IActionResult Robots()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var sb = new StringBuilder();
            sb.AppendLine("User-agent: *");
            foreach (var path in new[] { "/cms", "/Account/", "/dang-nhap", "/dang-ky", "/quen-mat-khau", "/dat-lai-mat-khau",
                                         "/cms-xac-thuc", "/Dashboard", "/quan-ly-san-pham", "/bai-viet-cua-toi", "/san-pham-quan-tam",
                                         "/Chat", "/Project", "/Contract", "/Seller", "/Notifications", "/Search" })
                sb.AppendLine("Disallow: " + path);
            sb.AppendLine();
            sb.AppendLine($"Sitemap: {baseUrl}/sitemap.xml");
            return Content(sb.ToString(), "text/plain", Encoding.UTF8);
        }

        [HttpGet("sitemap.xml")]
        public async Task<IActionResult> Sitemap()
        {
            var baseUrl = $"{Request.Scheme}://{Request.Host}";
            var xml = await _cache.GetOrCreateAsync("seo:sitemap:" + baseUrl, async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(1);
                return await BuildSitemapAsync(baseUrl);
            });
            return Content(xml!, "application/xml", Encoding.UTF8);
        }

        private async Task<string> BuildSitemapAsync(string baseUrl)
        {
            var urls = new List<(string Loc, DateTime? LastMod)>();
            foreach (var path in new[] { "/", "/cong-nghe", "/thiet-bi", "/tai-san-tri-tue", "/ocop", "/tim-mua-cong-nghe",
                                         "/tin-su-kien", "/chuyen-gia", "/nha-cung-ung", "/dich-vu-tu-van", "/lien-he", "/hoi-dap",
                                         "/gioi-thieu-chung-3", "/quy-dinh-chung-4" })
                urls.Add((path, null));

            var products = await _context.SanPhamCNTBs.AsNoTracking()
                .Where(x => x.LanguageId == 1 && x.StatusId == 3 && x.QueryString != null && x.QueryString != "")
                .Select(x => new { x.ID, x.QueryString, x.ProductType, x.Modified, x.PublishedDate })
                .ToListAsync();
            urls.AddRange(products.Select(x => (
                (x.ProductType == 4 ? "/ocop/" : "/san-pham/chi-tiet/") + x.QueryString + "-" + x.ID,
                x.Modified ?? x.PublishedDate)));

            var experts = await _context.NhaTuVans.AsNoTracking()
                .Where(x => x.LanguageId == 1 && x.StatusId == 3 && x.QueryString != null && x.QueryString != "")
                .Select(x => new { x.TuVanId, x.QueryString, x.Modified, x.Created })
                .ToListAsync();
            urls.AddRange(experts.Select(x => ("/chuyen-gia/" + x.QueryString + "-" + x.TuVanId, x.Modified ?? x.Created)));

            var suppliers = await _context.NhaCungUngs.AsNoTracking()
                .Where(x => x.LanguageId == 1 && x.IsActivated == true && x.QueryString != null && x.QueryString != "")
                .Select(x => new { x.CungUngId, x.QueryString, x.Modified, x.Created })
                .ToListAsync();
            urls.AddRange(suppliers.Select(x => ("/nha-cung-ung/" + x.QueryString + "-" + x.CungUngId, x.Modified ?? x.Created)));

            var news = await _context.Contents.AsNoTracking()
                .Where(x => x.LanguageId == 1 && x.StatusId == 3 && NewsMenuIds.Contains(x.MenuId ?? 0)
                            && x.QueryString != null && x.QueryString != "")
                .Select(x => new { x.Id, x.MenuId, x.QueryString, x.Modified, x.PublishedDate })
                .ToListAsync();
            urls.AddRange(news.Select(x => ("/" + x.MenuId + "/" + x.QueryString + "-" + x.Id, x.Modified ?? x.PublishedDate)));

            var settings = new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = false };
            using var ms = new MemoryStream();
            using (var w = XmlWriter.Create(ms, settings))
            {
                w.WriteStartDocument();
                w.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");
                foreach (var (loc, lastMod) in urls.DistinctBy(u => u.Loc).Take(50000))
                {
                    w.WriteStartElement("url");
                    w.WriteElementString("loc", baseUrl + loc);
                    if (lastMod.HasValue) w.WriteElementString("lastmod", lastMod.Value.ToString("yyyy-MM-dd"));
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteEndDocument();
            }
            return Encoding.UTF8.GetString(ms.ToArray());
        }
    }
}
