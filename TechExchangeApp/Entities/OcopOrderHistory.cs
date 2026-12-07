using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechExchangeApp.Entities
{
    /// <summary>
    /// Lịch sử thao tác trên đơn đặt mua / quan tâm (OcopOrderRequests): tạo, xác nhận, hoàn tất, hủy,
    /// cập nhật giá trị - thanh toán, khiếu nại / đổi trả. Chỉ ghi thêm, không sửa, xóa.
    /// </summary>
    [Table("OcopOrderHistories")]
    public class OcopOrderHistory
    {
        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }

        [StringLength(100)]
        public string HanhDong { get; set; } = "";

        /// <summary>Trạng thái đơn trước / sau thao tác (1=Mới gửi, 2=Đã xác nhận, 3=Hoàn tất, 4=Đã hủy); null nếu không đổi.</summary>
        public int? TuTrangThai { get; set; }
        public int? DenTrangThai { get; set; }

        [StringLength(2000)]
        public string? NoiDung { get; set; }

        public int? NguoiThucHien { get; set; }

        /// <summary>Người mua / Nhà cung ứng / Quản trị Sàn / Hệ thống.</summary>
        [StringLength(50)]
        public string? VaiTro { get; set; }

        public DateTime NgayTao { get; set; } = DateTime.Now;
    }

    /// <summary>Khiếu nại hoặc yêu cầu đổi trả của người mua trên một đơn.</summary>
    [Table("OcopOrderComplaints")]
    public class OcopOrderComplaint
    {
        public const int LoaiKhieuNai = 1, LoaiDoiTra = 2;
        public const int MoiGui = 1, DaPhanHoi = 2, DaDong = 3;

        [Key]
        public int Id { get; set; }

        public int OrderId { get; set; }

        /// <summary>1 = Khiếu nại, 2 = Yêu cầu đổi trả.</summary>
        public int Loai { get; set; } = LoaiKhieuNai;

        [Required, StringLength(2000)]
        public string NoiDung { get; set; } = "";

        /// <summary>1 = Mới gửi, 2 = Đã phản hồi, 3 = Đã đóng.</summary>
        public int TrangThai { get; set; } = MoiGui;

        [StringLength(2000)]
        public string? PhanHoi { get; set; }

        public int? NguoiPhanHoi { get; set; }

        [StringLength(50)]
        public string? VaiTroPhanHoi { get; set; }

        public DateTime? NgayPhanHoi { get; set; }

        public int NguoiTao { get; set; }

        public DateTime NgayTao { get; set; } = DateTime.Now;

        public DateTime? NgayDong { get; set; }

        public static string LoaiText(int loai) => loai == LoaiDoiTra ? "Yêu cầu đổi trả" : "Khiếu nại";

        public static string TrangThaiText(int t) => t switch
        {
            MoiGui => "Chờ xử lý",
            DaPhanHoi => "Đã phản hồi",
            DaDong => "Đã đóng",
            _ => "—"
        };
    }
}
