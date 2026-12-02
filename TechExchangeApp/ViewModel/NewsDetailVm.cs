using TechExchangeApp.Entities;

namespace TechExchangeApp.ViewModel
{
    public class NewsDetailVm
    {
        public long Id { get; set; }
        public int MenuId { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Content { get; set; }
        public string? Author { get; set; }
        public string? PublishedDateText { get; set; }

        public List<Album> Images { get; set; } = new();
        public List<RelatedNewsVm> Related { get; set; } = new();
    }

    public class RelatedNewsVm
    {
        public long Id { get; set; }
        public int? MenuId { get; set; }
        public string? Title { get; set; }
        public string? QueryString { get; set; }
        public DateTime? PublishedDate { get; set; }

        /// <summary>Builds the canonical URL: {domain}{MenuId}/{QueryString}-{Id}
        /// (menuId=44 "Tin tức" dùng prefix chữ tin-tuc-su-kien thay vì số)</summary>
        public string DetailUrl(string domain) =>
            $"{domain}{(MenuId == 44 ? "tin-tuc-su-kien" : MenuId?.ToString())}/{QueryString}-{Id}";

        /// <summary>URL theo ngôn ngữ: EN → {domain}en/news-event/{slug}-{id}, VI giữ nguyên.</summary>
        public string DetailUrl(string domain, bool isEn) =>
            isEn ? $"{domain}en/news-event/{QueryString}-{Id}" : DetailUrl(domain);
    }

    public class NewsCategoryVm
    {
        public int MenuId { get; set; }
        public string CategoryTitle { get; set; } = "";
        public string CategoryDescription { get; set; } = "";
        public List<NewsItemVm> Items { get; set; } = new();
        public List<NewsItemVm> FeaturedItems { get; set; } = new();
        public List<SiblingMenuVm> SiblingMenus { get; set; } = new();
        public List<NewsItemVm> LatestItems { get; set; } = new();
        public PagerVm Pager { get; set; } = new();
    }

    public class SiblingMenuVm
    {
        public int MenuId { get; set; }
        public string Title { get; set; } = "";
        public string QueryString { get; set; } = "";
        public bool IsActive { get; set; }
    }

    public class NewsItemVm
    {
        public long Id { get; set; }
        public int? MenuId { get; set; }
        public string Title { get; set; } = "";
        public string QueryString { get; set; } = "";
        public string? Image { get; set; }
        public string? Description { get; set; }
        public DateTime? PublishedDate { get; set; }

        public string DetailUrl(string domain)
        {
            var prefix = MenuId == 44 ? "tin-tuc-su-kien" : MenuId?.ToString();
            return $"{domain}{prefix}/{QueryString}-{Id}";
        }

        /// <summary>URL theo ngôn ngữ: EN → {domain}en/news-event/{slug}-{id}, VI giữ nguyên.</summary>
        public string DetailUrl(string domain, bool isEn) =>
            isEn ? $"{domain}en/news-event/{QueryString}-{Id}" : DetailUrl(domain);

        public string PublishedDateText =>
            PublishedDate.HasValue
                ? PublishedDate.Value.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) // L18: ngày/tháng/năm
                : "";
    }
}
