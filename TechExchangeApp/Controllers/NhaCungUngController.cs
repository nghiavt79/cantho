using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Helpers;
using TechExchangeApp.Web.Helpers;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Controllers
{
    public class NhaCungUngController : Controller
    {
        private readonly AppDbContext _context;
        private readonly string       _mainDomain;

        private const int DefaultPageSize  = 16;
        private const int PageWindow       = 5;
        private const int CateParentId     = 1;   // Categories.ParentId của nhóm Lĩnh vực

        public NhaCungUngController(AppDbContext context, IOptions<AppSettings> appSettings)
        {
            _context    = context;
            _mainDomain = appSettings.Value.MainDomain;
        }

        // =====================================================================
        // GET /nha-cung-ung.html
        // GET /nha-cung-ung?cateId=3&page=1
        // =====================================================================
        [HttpGet("nha-cung-ung")]
        [HttpGet("en/suppliers")]
        public IActionResult Index(int cateId = 0, int page = 1)
        {
            page = Math.Max(1, page);
            var langId = LangHelper.CurrentLangId(HttpContext);
            var isEn = LangHelper.IsEnglish(HttpContext);

            // ── Category sidebar ──────────────────────────────────────────
            var categories = _context.Categories
                .AsNoTracking()
                .Where(x => x.ParentId == CateParentId && x.LanguageId == langId)
                .OrderBy(x => x.Sort)
                .Select(x => new NhaCungUngCateVm { Id = x.CatId, Title = x.Title })
                .ToList();

            // ── Base query ────────────────────────────────────────────────
            IQueryable<NhaCungUng> baseQuery = _context.NhaCungUngs
                .AsNoTracking()
                .Where(x => x.LanguageId == langId && x.IsActivated == true);

            if (cateId > 0)
            {
                var cateStr = ";" + cateId + ";";
                // LinhVucId lưu cả hai dạng "9;12" và ";9;12;" nên bọc thêm dấu ; trước khi so
                baseQuery = baseQuery.Where(x =>
                    x.LinhVucId != null && (";" + x.LinhVucId + ";").Contains(cateStr));
            }

            var orderedQuery = baseQuery.OrderByDescending(x => x.Created);

            // ── Single-pass Count + Page ──────────────────────────────────
            int totalCount = orderedQuery.Count();

            var items = orderedQuery
                .Skip((page - 1) * DefaultPageSize)
                .Take(DefaultPageSize)
                .AsEnumerable()
                .Select(x => new NhaCungUngItemVm
                {
                    Id       = x.CungUngId,
                    FullName = x.FullName ?? "",
                    Slug     = x.QueryString ?? ProductController.MakeURLFriendly(x.FullName),
                    DiaChi   = x.DiaChi   ?? "",
                    Phone    = x.Phone    ?? "",
                    Email    = x.Email    ?? "",
                    Website  = x.Website  ?? "",
                    Rating   = x.Rating   ?? 0,
                    IsEnglish = isEn,
                    ImageUrl = ProductController.CookedImageURL("254-170", !string.IsNullOrEmpty(x.Logo) ? x.Logo : x.HinhDaiDien, _mainDomain)
                })
                .ToList();

            var vm = new NhaCungUngIndexVm
            {
                CateId      = cateId,
                CurrentPage = page,
                PageSize    = DefaultPageSize,
                TotalCount  = totalCount,
                Items       = items,
                Categories  = categories,
                Pages       = BuildPages(page, (int)Math.Ceiling((double)totalCount / DefaultPageSize))
            };

            return View(vm);
        }

        // =====================================================================
        // GET /nha-cung-ung/{slug}-{id}.html
        // =====================================================================
        [HttpGet("nha-cung-ung/{slug}-{id:int}")]
        [HttpGet("en/suppliers/{slug}-{id:int}")]
        public IActionResult Detail(string slug, int id)
        {
            var langId = LangHelper.CurrentLangId(HttpContext);
            var entity = _context.NhaCungUngs
                .FirstOrDefault(x =>
                    x.CungUngId  == id     &&
                    x.LanguageId == langId  &&
                    x.IsActivated == true
                );

            if (entity == null)
                return NotFound();

            // ── Increment view count (de-dup by session) ──────────────────
            string sessionKey = $"PageViewNCU_{id}";
            if (HttpContext.Session.GetString(sessionKey) == null)
            {
                entity.Viewed = (entity.Viewed ?? 0) + 1;
                HttpContext.Session.SetString(sessionKey, "1");
                _context.SaveChanges();
            }

            // ── Resolve category texts ────────────────────────────────────
            string linhVucText = ResolveCategoryText(entity.LinhVucId, langId, "<br>");
            string dichVuText  = ResolveCategoryText(entity.DichVu, langId, "<br>");

            // ── Resolve LoaiHinhToChuc ────────────────────────────────────
            var isEn = LangHelper.IsEnglish(HttpContext);
            var loaiHinhMap = isEn
                ? new Dictionary<string, string> {
                    {"VienNC","Research institute/center"}, {"TruongDH","University"},
                    {"DNKHCN","Science and technology enterprise"}, {"DNSX","Manufacturing enterprise"},
                    {"ToChucTG","Intermediary/consulting organization"}, {"Khac","Other"}
                }
                : new Dictionary<string, string> {
                    {"VienNC","Viện/Trung tâm nghiên cứu"}, {"TruongDH","Trường Đại học"},
                    {"DNKHCN","Doanh nghiệp KH&CN"}, {"DNSX","Doanh nghiệp sản xuất"},
                    {"ToChucTG","Tổ chức trung gian/Tư vấn"}, {"Khac","Khác"}
                };
            string loaiHinhText = "";
            if (!string.IsNullOrWhiteSpace(entity.LoaiHinhToChuc))
            {
                loaiHinhText = string.Join(", ",
                    entity.LoaiHinhToChuc.Split(';', StringSplitOptions.RemoveEmptyEntries)
                        .Select(code => loaiHinhMap.TryGetValue(code, out var t) ? t : code));
            }

            // ── Lượt đánh giá ─────────────────────────────────────────────
            int luotDanhGia = _context.EntityRatings
                .Count(x => x.EntityId == id && x.EntityType == TechExchangeApp.Enums.EntityTypes.NhaCungUng && x.StatusId == 1);

            // ── NhaCungUng khác (sidebar) ─────────────────────────────────
            var others = _context.NhaCungUngs
                .AsNoTracking()
                .Where(x => x.CungUngId != id && x.LanguageId == langId && x.IsActivated == true)
                .OrderByDescending(x => x.Created)
                .Take(8)
                .AsEnumerable()
                .Select(x => new NhaCungUngItemVm
                {
                    Id       = x.CungUngId,
                    FullName = x.FullName ?? "",
                    Slug     = x.QueryString ?? ProductController.MakeURLFriendly(x.FullName),
                    DiaChi   = x.DiaChi  ?? "",
                    Phone    = x.Phone   ?? "",
                    Email    = x.Email   ?? "",
                    Website  = x.Website ?? "",
                    Rating   = x.Rating  ?? 0,
                    IsEnglish = LangHelper.IsEnglish(HttpContext),
                    ImageUrl = ProductController.CookedImageURL("254-170", !string.IsNullOrEmpty(x.Logo) ? x.Logo : x.HinhDaiDien, _mainDomain)
                })
                .ToList();

            // ── Category sidebar ──────────────────────────────────────────
            var categories = _context.Categories
                .AsNoTracking()
                .Where(x => x.ParentId == CateParentId && x.LanguageId == langId)
                .OrderBy(x => x.Sort)
                .Select(x => new NhaCungUngCateVm { Id = x.CatId, Title = x.Title })
                .ToList();

            var vm = new NhaCungUngDetailVm
            {
                Id            = entity.CungUngId,
                Slug          = entity.QueryString ?? entity.FullName ?? "",
                FullName      = entity.FullName      ?? "",
                DiaChi        = entity.DiaChi        ?? "",
                Phone         = entity.Phone         ?? "",
                Fax           = entity.Fax           ?? "",
                Email         = entity.Email         ?? "",
                Website       = entity.Website       ?? "",
                NguoiDaiDien  = entity.NguoiDaiDien  ?? "",
                ChucVu        = entity.ChucVu        ?? "",
                ChucNang      = entity.ChucNangChinh ?? "",
                SanPham       = entity.SanPham        ?? "",
                LinhVucText   = linhVucText,
                DichVuText    = dichVuText,
                TenVietTat         = entity.TenVietTat ?? "",
                LoaiHinhToChucText = loaiHinhText,
                MaSoThue           = entity.MaSoThue ?? "",
                LogoUrl            = !string.IsNullOrEmpty(entity.Logo)
                    ? ImageHtmlHelper.ResolveImageUrl(entity.Logo, _mainDomain, "image/logoT.png") : null,
                VideoUrl           = entity.VideoUrl,
                ChungNhan          = entity.ChungNhan,
                ExhibitionBoothUrl = ExhibitionHelper.BoothUrl(
                    entity.OriginalId.HasValue ? _context.NhaCungUngs.AsNoTracking().FirstOrDefault(x => x.CungUngId == entity.OriginalId.Value) : entity,
                    _mainDomain),
                Rating        = entity.Rating ?? 0,
                LuotXem       = entity.Viewed  ?? 0,
                LuotDanhGia   = luotDanhGia,
                ImageUrl      = !string.IsNullOrEmpty(entity.HinhDaiDien)
                    ? ImageHtmlHelper.ResolveImageUrl(entity.HinhDaiDien, _mainDomain, "image/logoT.png") : null,
                NhaCungUngKhac = others,
                Categories     = categories
            };

            // ── Load products of this supplier ───────────────────────────
            var originSupplierId = entity.OriginalId ?? entity.CungUngId;
            var viProductIds = _context.SanPhamCNTBs
                .AsNoTracking()
                .Where(p => p.NCUId == originSupplierId)
                .Select(p => p.ID)
                .ToList();

            vm.Products = _context.SanPhamCNTBs
                .AsNoTracking()
                .Where(p => p.LanguageId == langId
                    && p.StatusId == 3
                    && (langId == LangHelper.En
                        ? p.OriginalId != null && viProductIds.Contains(p.OriginalId.Value)
                        : p.NCUId == entity.CungUngId))
                .OrderByDescending(p => p.PublishedDate)
                .Take(20)
                .AsEnumerable()
                .Select(p => new NhaCungUngProductVm
                {
                    Id          = p.ID,
                    Title       = p.Name ?? "",
                    Code        = p.Code ?? "",
                    Rating      = p.Rating ?? 0,
                    ProductType = p.ProductType,
                    PriceText   = p.OriginalPrice == null ? ""
                        : string.Format("{0:N0} {1}", p.OriginalPrice, p.Currency),
                    ImageUrl    = ProductController.CookedImageURL("254-170", p.QuyTrinhHinhAnh, _mainDomain),
                    Url         = langId == LangHelper.En
                        ? $"/en/products/{ProductController.MakeURLFriendly(p.Name)}-{p.ID}"
                        : $"/san-pham/chi-tiet/{ProductController.MakeURLFriendly(p.Name)}-{p.ID}"
                })
                .ToList();

            return View(vm);
        }

        // =====================================================================
        // PRIVATE HELPERS
        // =====================================================================

        /// <summary>
        /// Parses ";id1;id2;" format and resolves to category titles joined by separator.
        /// </summary>
        private string ResolveCategoryText(string? idString, int langId, string separator = ", ")
        {
            if (string.IsNullOrWhiteSpace(idString))
                return string.Empty;

            var ids = idString
                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var n) ? n : -1)
                .Where(n => n > 0)
                .ToList();

            if (ids.Count == 0)
                return string.Empty;

            return string.Join(separator,
                _context.Categories
                    .AsNoTracking()
                    .Where(x => ids.Contains(x.CatId) && x.LanguageId == langId)
                    .OrderBy(x => x.Sort)
                    .Select(x => x.Title)
                    .ToList()
            );
        }

        private static List<int> BuildPages(int current, int total)
        {
            if (total <= 1) return total == 1 ? new List<int> { 1 } : new List<int>();
            int from = Math.Max(1, current - PageWindow);
            int to   = Math.Min(total, current + PageWindow);
            return Enumerable.Range(from, to - from + 1).ToList();
        }
    }
}
