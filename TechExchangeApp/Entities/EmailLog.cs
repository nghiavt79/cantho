using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechExchangeApp.Entities
{
    /// <summary>
    /// Nhật ký gửi email: mỗi lần gọi IEmailSender ghi một dòng (xem tại CMS > Nhật ký gửi email).
    /// Không lưu nội dung thư vì có thể chứa mã OTP, liên kết đặt lại mật khẩu.
    /// Bảng tạo bằng Scripts/add-email-logs.sql.
    /// </summary>
    [Table("EmailLogs")]
    public class EmailLog
    {
        public const int Accepted = 1; // máy chủ thư đã nhận (chưa chắc đã vào hộp thư người nhận)
        public const int Failed   = 2;
        public const int Skipped  = 3; // không gửi vì kênh email đang tắt

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>Chức năng gọi gửi thư, ví dụ "OTP ký hợp đồng".</summary>
        [StringLength(100)]
        public string Source { get; set; } = "";

        [StringLength(500)]
        public string? ToEmail { get; set; }

        [StringLength(500)]
        public string? Subject { get; set; }

        public int? ProjectId { get; set; }

        public int Status { get; set; }

        /// <summary>Số lần đã thử kết nối máy chủ thư.</summary>
        public int Attempts { get; set; }

        /// <summary>Lý do không gửi được, viết cho cán bộ quản trị đọc.</summary>
        [StringLength(500)]
        public string? Reason { get; set; }

        /// <summary>Phản hồi của máy chủ thư hoặc thông báo lỗi kỹ thuật.</summary>
        [StringLength(2000)]
        public string? Detail { get; set; }

        /// <summary>Message-ID của thư, để tra trên máy chủ thư.</summary>
        [StringLength(255)]
        public string? MessageId { get; set; }

        public int DurationMs { get; set; }
    }
}
