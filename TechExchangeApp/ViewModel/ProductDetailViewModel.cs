using TechExchangeApp.Entities;

namespace TechExchangeApp.ViewModel
{
    public class ProductDetailViewModel
    {
        public SanPhamCNTB Product { get; set; }

        public string CategoryTitle { get; set; }

        /// <summary>Xuất xứ hiển thị: ô nhập tay, trống thì lấy tên theo XuatXuId.</summary>
        public string? OriginName { get; set; }
        
        // Ensure these properties are explicitly public and available
        public string SupplierName { get; set; }
        public string SupplierUrl { get; set; }

        public List<Category> Industries { get; set; }
        public List<NhaCungUng> Suppliers { get; set; }

        public List<VSImage> Images { get; set; }
        public List<Category> RelatedCategories { get; set; }

        public List<KeywordVm> Keywords { get; set; }
       
        // Note: RelatedProducts type might have been causing issues if mismatched
        public List<ProductRelatedItemVm> RelatedProducts { get; set; }

        public int RatingCount { get; set; }
        public int Viewed { get; set; }

        // Video
        public bool IsYoutube { get; set; }
        public string YoutubeEmbedUrl { get; set; }
        public string VideoFileUrl { get; set; }

        // UI flags
        public int TypeId { get; set; }

        // QR in nhãn sản phẩm (HSMT C.5) — trỏ về URL chi tiết chuẩn
        public string? CanonicalUrl { get; set; }
        public string? QrDataUri { get; set; }

        // Quan tâm sản phẩm (HSMT B.3.3)
        public bool IsFavorite { get; set; }
        public int FavoriteCount { get; set; }

        // Vị trí trưng bày tại Sàn (HSMT A.3.4), vd "Phòng trưng bày 1 – A-03"
        public string? ShowroomLocation { get; set; }
        public string? ExhibitionBoothUrl { get; set; }   // gian hàng Triển lãm 3D của NCC
    }

    public class KeywordVm
    {
        public int KeywordId { get; set; }
        public string Keyword { get; set; }
    }
}
