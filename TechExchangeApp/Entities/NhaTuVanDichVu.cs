using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechExchangeApp.Entities
{
    /// <summary>
    /// Dịch vụ tư vấn chuyên sâu của chuyên gia (bảng trung gian, N08).
    /// TuVanId = bản gốc tiếng Việt (bản tiếng Anh dùng chung qua OriginalId).
    /// Lưu cả mã (DichVuId = Category.CatId, ParentId = 2) để lọc và tên (TenDichVu) để hiển thị.
    /// Ô NhaTuVan.DichVu chỉ còn dùng cho đoạn mô tả dịch vụ bằng chữ.
    /// </summary>
    [Table("NhaTuVanDichVu")]
    public class NhaTuVanDichVu
    {
        [Key]
        public int Id { get; set; }
        public int TuVanId { get; set; }
        public int DichVuId { get; set; }
        [StringLength(500)]
        public string TenDichVu { get; set; } = "";
    }
}
