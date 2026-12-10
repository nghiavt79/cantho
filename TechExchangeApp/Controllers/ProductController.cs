using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Text;
using System.Text.RegularExpressions;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Helpers;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Controllers
{
    public class ProductController : Controller
    {
        private readonly IProductService _productService;
        private readonly AppDbContext _context;
        private readonly string _mainDomain;

        public ProductController(IProductService productService, AppDbContext context, IOptions<AppSettings> appSettings)
        {
            _productService = productService;
            _context = context;
            _mainDomain = appSettings.Value.MainDomain;
        }

        // ================== PRODUCT TYPE CONSTANTS ==================

        private static class ProductTypeConstants
        {
            public const int CongNghe      = 1;
            public const int ThietBi       = 2;
            public const int TaiSanTriTue = 3;
        }

        // ================== INDEX (PORT TỪ WEBFORMS — legacy fallback) ==================

        public async Task<IActionResult> Index(int catId = 1)
        {
            var lang = LangHelper.CurrentLangId(HttpContext);

            var categories = _context.Categories
                .Where(x => x.ParentId == catId && x.MainCate == true && x.LanguageId == lang)
                .OrderBy(x => x.Sort)
                .ToList();

            var model = new ProductIndexViewModel();
            model.NewProducts = await _productService.GetNewProductsAsync(12, languageId: lang);

            foreach (var cate in categories)
            {
                var products = await _productService.GetProductsByCategoryAsync(cate.CatId, lang, 4);

                model.Categories.Add(new CategoryBlockVm
                {
                    Category = cate,
                    Products = products
                });
            }

            return View(model);
        }

        // ================== SPLIT INDEX ACTIONS BY PRODUCT TYPE ==================

        // Route: /san-pham — unified listing across all 3 product types, with a type label per card
        public async Task<IActionResult> TatCaSanPham(int type = 0, int page = 1, int pageSize = 12, int display = 0)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 12;
            var langId = LangHelper.CurrentLangId(HttpContext);

            var baseQuery = _context.SanPhamCNTBs
                .AsNoTracking()
                .Where(x => x.LanguageId == langId && x.StatusId == 3 && (x.ProductType == 1 || x.ProductType == 2 || x.ProductType == 3));

            // Lọc hình thức trưng bày (HSMT B.1.4): 1 = trực tuyến, 2 = trưng bày tại Sàn; "Cả hai" thuộc cả 2 nhóm
            if (display == DisplayModes.Online)
                baseQuery = baseQuery.Where(x => x.DisplayMode == DisplayModes.Online || x.DisplayMode == DisplayModes.Both);
            else if (display == DisplayModes.Showroom)
                baseQuery = baseQuery.Where(x => x.DisplayMode == DisplayModes.Showroom || x.DisplayMode == DisplayModes.Both);
            else
                display = 0;

            // Tổng theo từng loại cho nhãn tab (độc lập với bộ lọc đang chọn)
            var totalCongNghe = await baseQuery.CountAsync(x => x.ProductType == ProductTypeConstants.CongNghe);
            var totalThietBi = await baseQuery.CountAsync(x => x.ProductType == ProductTypeConstants.ThietBi);
            var totalTaiSanTriTue = await baseQuery.CountAsync(x => x.ProductType == ProductTypeConstants.TaiSanTriTue);

            // Lọc theo loại nếu chọn tab cụ thể (1/2/3); type = 0 là tất cả
            var filtered = baseQuery;
            if (type == 1 || type == 2 || type == 3)
                filtered = filtered.Where(x => x.ProductType == type);

            var total = await filtered.CountAsync();

            var products = await filtered
                .OrderByDescending(x => x.PublishedDate ?? x.Modified ?? x.Created)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new SanPhamCNTB
                {
                    ID = x.ID,
                    Name = x.Name,
                    ProductType = x.ProductType,
                    QuyTrinhHinhAnh = x.QuyTrinhHinhAnh,
                    // MoTaNgan phủ ~4.302/4.314 SP → không kéo cột LOB MoTa ở listing (tránh đọc LOB, 233ms→28ms).
                    MoTaNgan = x.MoTaNgan
                })
                .ToListAsync();

            var model = new AllProductsViewModel
            {
                Products = products,
                TotalCongNghe = totalCongNghe,
                TotalThietBi = totalThietBi,
                TotalTaiSanTriTue = totalTaiSanTriTue,
                CurrentType = type,
                CurrentDisplay = display,
                CurPage = page,
                PageSize = pageSize,
                Total = total
            };

            BuildAllProductsPager(model);

            return View(model);
        }

        // Dựng danh sách số trang cho /san-pham (cửa sổ ±5 quanh trang hiện tại)
        private static void BuildAllProductsPager(AllProductsViewModel vm)
        {
            int totalPage = vm.PageSize > 0 ? (int)Math.Ceiling((double)vm.Total / vm.PageSize) : 1;
            if (totalPage < 1) totalPage = 1;

            int start = Math.Max(1, vm.CurPage - 5);
            int end = Math.Min(totalPage, vm.CurPage + 5);
            for (int p = start; p <= end; p++)
                vm.Pages.Add(new PageItemVm { Page = p, IsActive = p == vm.CurPage });
        }

        // Route: /cong-nghe.html
        public Task<IActionResult> CongNghe()
            => BuildIndexByProductTypeAsync(ProductTypeConstants.CongNghe, "Công nghệ");

        // Route: /thiet-bi.html
        public Task<IActionResult> ThietBi()
            => BuildIndexByProductTypeAsync(ProductTypeConstants.ThietBi, "Thiết bị");

        // Route: /tai-san-tri-tue.html
        public Task<IActionResult> TaiSanTriTue()
            => BuildIndexByProductTypeAsync(ProductTypeConstants.TaiSanTriTue, "Tài sản trí tuệ");

        private async Task<IActionResult> BuildIndexByProductTypeAsync(int productType, string pageTitle)
        {
            var lang = LangHelper.CurrentLangId(HttpContext);
            ViewData["PageTitle"] = pageTitle;

            var allCategories = _context.Categories
                .Where(x => x.ParentId == 1 && x.MainCate == true && x.LanguageId == lang)
                .OrderBy(x => x.Sort)
                .ToList();

            var model = new ProductIndexViewModel();
            model.NewProducts = await _productService.GetNewProductsByProductTypeAsync(productType, 16, lang);
            model.AllCategories = allCategories;

            // Hero stats from DB
            model.TotalProducts = _context.SanPhamCNTBs
                .Count(x => x.ProductType == productType && x.LanguageId == lang && x.StatusId == 3);
            model.TotalCategories = allCategories.Count;
            model.TotalSuppliers = _context.NhaCungUngs
                .Count(x => x.LanguageId == lang && x.StatusId == 3);

            foreach (var cate in allCategories)
            {
                var products = await _productService
                    .GetProductsByCategoryAndProductTypeAsync(cate.CatId, productType, lang, 4);

                if (!products.Any()) continue; // skip categories with no matching products

                model.Categories.Add(new CategoryBlockVm
                {
                    Category = cate,
                    Products = products
                });
            }

            // View name matches the calling action: CongNghe / ThietBi / SanPhamTriTue
            return View(model);
        }

        // ================== ADD CART (PORT TỪ btnAddCart_Click) ==================
        [HttpPost]
        public IActionResult AddCart(int productId)
        {
            var cartId = HttpContext.Session.GetString("CartId");
            var userId = HttpContext.Session.GetInt32("UserId");

            if (string.IsNullOrEmpty(cartId))
                return Redirect($"{_mainDomain}gio-hang");

            var check = _context.ShoppingCarts.FirstOrDefault(x =>
                x.CartId == cartId &&
                x.ProductId == productId &&
                x.TypeId == 1);

            if (check == null)
            {
                var cart = new ShoppingCart
                {
                    CartId = cartId,
                    ProductId = productId,
                    UserId = userId,
                    DateCreated = DateTime.Now,
                    Quantity = 1,
                    TypeId = 1,
                    Domain = string.IsNullOrWhiteSpace(_mainDomain) ? "mekongx.vn" : new Uri(_mainDomain).Host
                };

                _context.ShoppingCarts.Add(cart);
                _context.SaveChanges();
            }

            HttpContext.Session.SetString("LastURL", Request.Path);
            return Redirect($"{_mainDomain}gio-hang");
        }

        // ================== DETAIL (GIỮ NGUYÊN) ==================


        // Legacy route {menu}-cong-nghe-thiet-bi/{typeId}/{slug}-{id} — 301-redirect to the new san-pham/chi-tiet/... URL
        public async Task<IActionResult> DetailLegacyRedirect(int id)
        {
            var product = await _productService.GetProductByIdAsync(id, LangHelper.CurrentLangId(HttpContext));
            if (product == null)
                return Redirect($"{_mainDomain}san-pham");

            var slug = MakeURLFriendly(product.Name);

            if (product.ProductType == 4)
                return RedirectPermanent($"{_mainDomain}ocop/{slug}-{id}");

            return RedirectPermanent($"{_mainDomain}san-pham/chi-tiet/{slug}-{id}");
        }

        public async Task<IActionResult> Detail(int id)
        {
            // Legacy redirects, could also use _mainDomain if they were internal, but seem specific. Keeping hardcoded external redirects as is for safety unless user wants all converted.
            if (id == 1311)
                return RedirectPermanent("http://techport.vn/2-cong-nghe-thiet-bi/1/thiet-bi-dong-goi-hut-chan-khong-1311");

            if (id == 8512)
                return RedirectPermanent("http://techport.vn/2-cong-nghe-thiet-bi/1/thiet-bi-dong-goi-bot-tu-dong-goi-lon--8512");

            var langId = LangHelper.CurrentLangId(HttpContext);
            var product = await _productService.GetProductByIdAsync(id, langId);

            if (product == null)
                return LangHelper.IsEnglish(HttpContext) ? NotFound() : Redirect($"{_mainDomain}san-pham");

            var model = new ProductDetailViewModel
            {
                Product = product,
                TypeId = product.TypeId ?? 0,
                CategoryTitle = GetCategoryTitle(id),
                Industries = GetIndustries(),
                Suppliers = GetSuppliers(),
                Images = GetImages(id),
                RelatedCategories = GetRelatedCategories(1),
                Keywords = GetKeywords(id),
                RatingCount = GetRatingCount(id)
            };

            model.OriginName = product.XuatXu;
            if (string.IsNullOrWhiteSpace(model.OriginName) && product.XuatXuId.HasValue)
                model.OriginName = await _context.XuatXus.Where(x => x.Id == product.XuatXuId.Value).Select(x => x.Title).FirstOrDefaultAsync();

            MapSupplier(model, product);
            MapVideo(model, product);

            // QR trỏ về URL chi tiết chuẩn (HSMT C.5)
            var detailSlug = MakeURLFriendly(product.Name);
            model.CanonicalUrl = LangHelper.IsEnglish(HttpContext)
                ? $"{_mainDomain}en/products/{detailSlug}-{id}"
                : $"{_mainDomain}san-pham/chi-tiet/{detailSlug}-{id}";
            model.QrDataUri = QrCodeHelper.ToPngDataUri(model.CanonicalUrl);

            // Quan tâm sản phẩm (HSMT B.3.3) — lưu theo ID bản gốc tiếng Việt
            var favId = product.LanguageId == LangHelper.En && product.OriginalId.HasValue ? product.OriginalId.Value : id;
            model.FavoriteCount = await _context.ProductFavorites.CountAsync(f => f.SanPhamId == favId);
            if (int.TryParse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var currentUserId))
                model.IsFavorite = await _context.ProductFavorites.AnyAsync(f => f.SanPhamId == favId && f.UserId == currentUserId);

            // Vị trí trưng bày tại Sàn (HSMT A.3.4)
            model.ShowroomLocation = await (from s in _context.ShowroomSlots
                                            join r in _context.Showrooms on s.ShowroomId equals r.Id
                                            where s.SanPhamId == favId && s.IsActive && r.IsActive
                                            select r.Name + " – " + s.Code).FirstOrDefaultAsync();

            return View(model);
        }

        //Helpers to be refactored into CommonService later
        private string GetCategoryTitle(int productId)
        {
            var langId = LangHelper.CurrentLangId(HttpContext);
            // Nguồn chính: cột CategoryId trên SanPhamCNTB (CMS ghi category vào đây).
            var catIdStr = _context.SanPhamCNTBs
                .Where(x => x.ID == productId)
                .Select(x => x.CategoryId)
                .FirstOrDefault();

            int catId = 0;
            if (!string.IsNullOrWhiteSpace(catIdStr))
            {
                var first = catIdStr.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .FirstOrDefault();
                int.TryParse(first, out catId);
            }

            // Dự phòng: bảng nối cũ (dữ liệu import) nếu cột CategoryId trống.
            if (catId == 0)
            {
                catId = _context.SanPhamCNTBCategories
                    .Where(x => x.SanPhamCNTBId == productId)
                    .Select(x => x.CatId)
                    .FirstOrDefault();
            }

            if (catId == 0) return "";
            return _context.Categories.Where(x => x.CatId == catId && x.LanguageId == langId).Select(x => x.Title).FirstOrDefault() ?? "";
        }
        private List<Category> GetIndustries() => _context.Categories.Where(x => x.ParentId == 1 && x.LanguageId == LangHelper.CurrentLangId(HttpContext)).OrderBy(x => x.Sort).ToList();
        private List<NhaCungUng> GetSuppliers() => _context.NhaCungUngs.OrderBy(x => x.FullName).ToList();
        
        private void MapSupplier(ProductDetailViewModel vm, SanPhamCNTB p) {
             if (p.NCUId == null) return;
            var isEn = LangHelper.IsEnglish(HttpContext);
            var supplier = isEn
                ? _context.NhaCungUngs.FirstOrDefault(x => x.OriginalId == p.NCUId && x.LanguageId == LangHelper.En)
                : _context.NhaCungUngs.FirstOrDefault(x => x.CungUngId == p.NCUId);
            supplier ??= _context.NhaCungUngs.FirstOrDefault(x => x.CungUngId == p.NCUId);
            if (supplier == null) return;
            vm.SupplierName = supplier.FullName;
            vm.SupplierUrl = isEn
                ? $"{_mainDomain}en/suppliers/{MakeURLFriendly(supplier.FullName)}-{supplier.CungUngId}"
                : $"{_mainDomain}nha-cung-ung/{MakeURLFriendly(supplier.FullName)}-{supplier.CungUngId}";
            // Số gian hàng nằm trên bản VI (p.NCUId)
            var boothSupplier = supplier.CungUngId == p.NCUId ? supplier : _context.NhaCungUngs.AsNoTracking().FirstOrDefault(x => x.CungUngId == p.NCUId);
            vm.ExhibitionBoothUrl = ExhibitionHelper.BoothUrl(boothSupplier, _mainDomain);
        }
        
        private List<VSImage> GetImages(int contentId) => _context.VSImages.Where(x => x.ContentId == contentId && x.StatusId == 1).OrderBy(x => x.Id).ToList();
        private List<Category> GetRelatedCategories(int parentId) => _context.Categories.Where(x => x.ParentId == parentId && x.LanguageId == LangHelper.CurrentLangId(HttpContext) && x.MainCate == true).OrderBy(x => x.Sort).ToList();
        
        private List<KeywordVm> GetKeywords(int productId) {
             return (from lk in _context.KeywordLienKets join k in _context.KeywordEntities on lk.KeywordId equals k.KeywordID where lk.TargetId == productId && lk.TypeId == 1 select new KeywordVm { KeywordId = (int)k.KeywordID, Keyword = k.Keyword }).Distinct().ToList();
        }
        
        private void MapVideo(ProductDetailViewModel vm, SanPhamCNTB p) {
            if (p.IsYoutube == true && !string.IsNullOrEmpty(p.URL)) { vm.IsYoutube = true; vm.YoutubeEmbedUrl = $"https://www.youtube.com/embed/{p.URL}"; } else { vm.VideoFileUrl = p.URL; }
        }
        private int GetRatingCount(int productId) =>
            _context.EntityRatings.Count(x => x.EntityId == productId && x.EntityType == TechExchangeApp.Enums.EntityTypes.SanPhamCNTB && x.StatusId == 1);
        // View counter is now handled by _EntityRating widget JS via /api/entity/.../view/increase


        public async Task<IActionResult> ProductByCate(int cateId, int page = 1, int pageSize = 12, string? keyword = null, string sort = "newest", string[]? price = null, string[]? status = null)
        {
            var model = new ProductByCateViewModel
            {
                CateId = cateId,
                CurPage = page,
                PageSize = pageSize,
                Keyword = string.IsNullOrWhiteSpace(keyword) ? null : keyword.Trim(),
                Sort = string.IsNullOrWhiteSpace(sort) ? "newest" : sort,
                PriceFilters = (price ?? Array.Empty<string>()).Where(v => v is "contact" or "0-5" or "5-20" or "20+").Distinct().ToList(),
                StatusFilters = (status ?? Array.Empty<string>()).Where(v => v is "ready" or "intro" or "consult").Distinct().ToList(),
                MainDomain = _mainDomain
            };

            await LoadProductsAsync(model);
            LoadCategories(model);

            // All top-level categories for sidebar navigation
            model.AllCategories = _context.Categories
                .Where(x => x.ParentId == 1 && x.MainCate == true)
                .OrderBy(x => x.Sort)
                .ToList();

            return View(model);
        }

        private async Task LoadProductsAsync(ProductByCateViewModel vm)
        {
            var langId = LangHelper.CurrentLangId(HttpContext);
            var isEn = LangHelper.IsEnglish(HttpContext);
            vm.Total = await _productService.GetProductCountByCategoryAsync(vm.CateId, langId, vm.Keyword, vm.PriceFilters, vm.StatusFilters);
            var list = await _productService.GetPagedProductsByCategoryAsync(vm.CateId, langId, vm.CurPage, vm.PageSize, vm.Keyword, vm.Sort, vm.PriceFilters, vm.StatusFilters);

            // Nạp trước supplier & category theo mẻ (1 query mỗi loại) — tránh N+1 trong vòng lặp.
            var ncuIds = list.Where(r => r.NCUId != null).Select(r => r.NCUId!.Value).Distinct().ToList();
            var supplierMap = ncuIds.Count == 0
                ? new Dictionary<int, string?>()
                : await _context.NhaCungUngs.AsNoTracking()
                    .Where(x => ncuIds.Contains(x.CungUngId))
                    .ToDictionaryAsync(x => x.CungUngId, x => x.FullName);

            var catIds = list
                .Select(r => int.TryParse(r.CategoryId, out var v) ? v : 0)
                .Where(v => v != 0).Distinct().ToList();
            var catMap = catIds.Count == 0
                ? new Dictionary<int, string?>()
                : await _context.Categories.AsNoTracking()
                    .Where(c => catIds.Contains(c.CatId))
                    .ToDictionaryAsync(c => c.CatId, c => c.Title);

            foreach (var row in list)
            {
                // Supplier: lookup via NCUId → NhaCungUng.FullName (từ map đã nạp sẵn)
                string supplierName = "Đang cập nhật";
                if (row.NCUId != null && supplierMap.TryGetValue(row.NCUId.Value, out var fullName)
                    && !string.IsNullOrWhiteSpace(fullName))
                    supplierName = fullName;

                // Description: strip HTML, truncate (listing chỉ dùng MoTaNgan)
                var descRaw = Regex.Replace(row.MoTaNgan ?? "", "<.*?>", " ").Trim();
                descRaw = System.Net.WebUtility.HtmlDecode(descRaw).Trim();
                var desc = descRaw.Length > 110 ? descRaw.Substring(0, 107).Trim() + "..." : descRaw;

                // Category name (từ map đã nạp sẵn)
                string? catName = int.TryParse(row.CategoryId, out var catIdParsed)
                    && catMap.TryGetValue(catIdParsed, out var t) ? t : null;

                var item = new ProductItemVm
                {
                    ProductId = row.ID,
                    Title = row.Name,
                    Code = row.Code,
                    Star = row.Rating ?? 0,
                    IsSC = row.TypeId == 2,
                    IsNC = row.TypeId == 3,
                    Description = desc,
                    SupplierName = supplierName,
                    CategoryName = catName,
                    PriceText = row.OriginalPrice == null ? "" : FormatCurrencyOto((decimal?)row.OriginalPrice, row.Currency),
                    ImageUrl = string.IsNullOrEmpty(row.QuyTrinhHinhAnh) ? (row.TypeId == 2 ? _mainDomain + "images/sangche.png" : _mainDomain + "images/research.jpg") : CookedImageURL("254-170", row.QuyTrinhHinhAnh),
                    Url = isEn
                        ? _mainDomain + "en/products/" + MakeURLFriendly(row.Name) + "-" + row.ID
                        : row.ProductType == 4
                        ? _mainDomain + "ocop/" + MakeURLFriendly(row.Name) + "-" + row.ID
                        : _mainDomain + "san-pham/chi-tiet/" + MakeURLFriendly(row.Name) + "-" + row.ID
                };
                vm.Products.Add(item);
            }

            var cate = _context.Categories.FirstOrDefault(x => x.CatId == vm.CateId && x.LanguageId == langId);
            if (cate != null)
            {
                vm.CateTitle = cate.Title;
                vm.PageTitle = cate.Title;
                vm.Description = cate.Description;
                ViewData["MetaDescription"] = cate.Description;
                ViewData["MetaKeywords"] = cate.LogoURL;
            }

            BuildPager(vm);
        }

        private void LoadCategories(ProductByCateViewModel vm)
        {
             var langId = LangHelper.CurrentLangId(HttpContext);
             var isEn = LangHelper.IsEnglish(HttpContext);
             var list = _context.Categories.Where(x => x.ParentId == vm.CateId && x.LanguageId == langId && x.MainCate == true).OrderBy(x => x.Sort).ToList();
            foreach (var row in list) { vm.Categories.Add(new CategoryItemVm { Title = row.Title, Url = isEn ? _mainDomain + "en/products/category/" + MakeURLFriendly(row.QueryString) + "-" + row.CatId : _mainDomain + "san-pham/" + MakeURLFriendly(row.QueryString) + "-" + row.CatId + "" }); }
        }
        private void BuildPager(ProductByCateViewModel vm)
        {
             int totalPage = (vm.Total % vm.PageSize == 0) ? vm.Total / vm.PageSize : vm.Total / vm.PageSize + 1;
            int page2Show = 10;
            IEnumerable<int> left = vm.CurPage <= page2Show ? Enumerable.Range(1, vm.CurPage) : Enumerable.Range(vm.CurPage - page2Show, page2Show);
            IEnumerable<int> right = vm.CurPage + page2Show <= totalPage ? Enumerable.Range(vm.CurPage, page2Show + 1) : Enumerable.Range(vm.CurPage, totalPage - vm.CurPage + 1);
            foreach (var p in left.Union(right)) { vm.Pages.Add(new PageItemVm { Page = p, IsActive = p == vm.CurPage }); }
        }

        [HttpGet]

        public IActionResult AddToCart(int id)
        {
            AddShoppingCart(id);
            HttpContext.Session.SetString("LastURL", Request.Path);
            return Redirect(_mainDomain + "gio-hang");
        }

        private void AddShoppingCart(int productId)
        {
             var cartId = HttpContext.Session.GetString("CartId");
            var userId = HttpContext.Session.GetInt32("UserId");
            var check = _context.ShoppingCarts.FirstOrDefault(x => x.CartId == cartId && x.ProductId == productId && x.TypeId == 1);
            if (check == null) {
                _context.ShoppingCarts.Add(new ShoppingCart { CartId = cartId, ProductId = productId, UserId = userId, Quantity = 1, TypeId = 1, DateCreated = DateTime.Now, Domain = _mainDomain });
                _context.SaveChanges();
            }
        }

        [HttpGet]
        public async Task<IActionResult> RelatedProducts(int productId)
        {
            const int languageId = 1;

            var related = await _productService.GetRelatedProductsAsync(productId, languageId, 6);
            
            var relatedVms = related.Select(row => new ProductRelatedItemVm
                {
                    Id = row.ID,
                    Title = row.Name,
                    Star = row.Rating ?? 0,
                    ImageUrl = string.IsNullOrEmpty(row.QuyTrinhHinhAnh) ? (row.TypeId == 2 ? _mainDomain + "images/sangche.png" : _mainDomain + "images/research.jpg") : CookedImageURL("254-170", row.QuyTrinhHinhAnh),
                    PriceText = row.OriginalPrice == null ? "" : FormatCurrencyOto((decimal?)row.OriginalPrice, row.Currency),
                    Url = row.ProductType == 4
                        ? _mainDomain + "ocop/" + MakeURLFriendly(row.Name) + "-" + row.ID
                        : _mainDomain + "san-pham/chi-tiet/" + MakeURLFriendly(row.Name) + "-" + row.ID
                })
                .ToList();

            return PartialView("_ProductRelated", relatedVms);
        }

        // =====================================
        // Changed to INSTANCE method to use _mainDomain
        // NOTE: This breaks static usage in Views if Views call `ProductController.CookedImageURL`.
        // I will keep it STATIC but add a parameter default or overload? 
        // No, static cannot access _mainDomain.
        // I will change it to INSTANCE. 
        // AND I will verify if Views are calling it. YES, my previous edit to `_CongNgheMoiCapNhat.cshtml` called it statically: `TechExchangeApp.Controllers.ProductController.CookedImageURL`.
        // This is a breaking change for the View.
        // FIX: I will keep a static version that takes domain as parameter, and an instance version that uses injected domain.
        // OR better: Create a dedicated static helper class for purely functional transformation if possible, or View Service.
        // For now, to satisfy "Make it common" and "Load from AppSettings", I'll provide a static version that *requires* the domain, so callers must provide it (e.g. from their own injection).
        // 
        // actually, `_CongNgheMoiCapNhat.cshtml` can inject `IOptions<AppSettings>` too!
        // That is the "Pro" way.
        // So I will change the static method to accept `mainDomain` string.
        // And update the View to inject options and pass it.
        //
        // Strategy:
        // 1. helper `CookedImageURL(string size, string? imageUrl, string mainDomain)` (static)
        // 2. Controller instance method `CookedImageURL(string size, string? imageUrl)` (calls static with _mainDomain) (convenience)
        // 3. View updates.
        //
        // =====================================
        
        public string CookedImageURL(string size, string? imageUrl) => CookedImageURL(size, imageUrl, _mainDomain);

        public static string CookedImageURL(string size, string? imageUrl, string mainDomain) {
            if (string.IsNullOrWhiteSpace(imageUrl)) return $"{mainDomain.TrimEnd('/')}/images/{size}_noImage.jpg";

            // Nếu URL absolute → vẫn thêm prefix size vào filename
            if (imageUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                imageUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                var fileName = Path.GetFileName(imageUrl);
                if (string.Equals(size, "org", StringComparison.OrdinalIgnoreCase)) return imageUrl;
                if (fileName.StartsWith(size + "-", StringComparison.OrdinalIgnoreCase)) return imageUrl;
                return imageUrl.Replace(fileName, $"{size}-{fileName}");
            }

            // Relative path → ghép domain
            imageUrl = $"{mainDomain.TrimEnd('/')}/{imageUrl.TrimStart('/')}";
            var fn = Path.GetFileName(imageUrl);
            if (string.Equals(size, "org", StringComparison.OrdinalIgnoreCase)) return imageUrl;
            if (fn.StartsWith(size + "-", StringComparison.OrdinalIgnoreCase)) return imageUrl;
            return imageUrl.Replace(fn, $"{size}-{fn}");
        }
        
        public static string MakeURLFriendly(string? input) {
             if (string.IsNullOrWhiteSpace(input)) return string.Empty;
            var str = input.ToLower().Trim();
            var old = str;
            const string findText = "ä|à|á|ạ|ả|ã|â|ầ|ấ|ậ|ẩ|ẫ|ă|ằ|ắ|ặ|ẳ|ẵ|ç|è|é|ẹ|ẻ|ẽ|ê|ề|ế|ệ|ể|ễ|ì|í|î|ị|ỉ|ĩ|ö|ò|ó|ọ|ỏ|õ|ô|ồ|ố|ộ|ổ|ỗ|ơ|ờ|ớ|ợ|ở|ỡ|ü|ù|ú|ụ|ủ|ũ|ư|ừ|ứ|ự|ử|ữ|ỳ|ý|ỵ|ỷ|ỹ|đ";
            const string replaceText = "a|a|a|a|a|a|a|a|a|a|a|a|a|a|a|a|a|a|c|e|e|e|e|e|e|e|e|e|e|e|i|i|i|i|i|i|o|o|o|o|o|o|o|o|o|o|o|o|o|o|o|o|o|o|u|u|u|u|u|u|u|u|u|u|u|u|y|y|y|y|y|d";
            var findArr = findText.Split('|'); var replaceArr = replaceText.Split('|');
            for (int i = 0; i < findArr.Length; i++) str = str.Replace(findArr[i], replaceArr[i]);
            str = Regex.Replace(str, @"[^a-z0-9]", "-");
            str = Regex.Replace(str, @"-+", "-").Trim('-');
            if (str.Length < 3) str = old.Replace(" ", "-").Replace(".", "-").Replace("?", "-");
            return str;
        }
        public static string FormatCurrencyOto(decimal? price, string? currency)  { if (price == null) return ""; return string.Format("{0:N0} {1}", price, currency); }
    }
}
