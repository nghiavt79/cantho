using TechExchangeApp.Data;
using TechExchangeApp.Entities;

namespace TechExchangeApp.Services
{
    /// <summary>Trạng thái và lịch sử đơn đặt mua / quan tâm (OcopOrderRequests), dùng chung cho trang người dùng và CMS.</summary>
    public static class OcopOrderLog
    {
        public const int MoiGui = 1, DaXacNhan = 2, HoanTat = 3, DaHuy = 4;
        public const string VaiTroNguoiMua = "Người mua", VaiTroNhaCungUng = "Nhà cung ứng", VaiTroQuanTri = "Quản trị Sàn";

        public static string StatusText(int statusId) => statusId switch
        {
            MoiGui => "Mới gửi",
            DaXacNhan => "Đã xác nhận",
            HoanTat => "Hoàn tất",
            DaHuy => "Đã hủy",
            _ => "Không xác định"
        };

        public static string StatusBadge(int statusId) => statusId switch
        {
            MoiGui => "bg-secondary",
            DaXacNhan => "bg-info",
            HoanTat => "bg-success",
            DaHuy => "bg-danger",
            _ => "bg-secondary"
        };

        /// <summary>Thêm một dòng lịch sử (chưa SaveChanges).</summary>
        public static void Add(AppDbContext db, int orderId, string hanhDong, int? tu, int? den, string? noiDung, int? nguoiThucHien, string vaiTro)
        {
            db.OcopOrderHistories.Add(new OcopOrderHistory
            {
                OrderId = orderId,
                HanhDong = hanhDong,
                TuTrangThai = tu,
                DenTrangThai = den,
                NoiDung = string.IsNullOrWhiteSpace(noiDung) ? null : (noiDung.Length > 2000 ? noiDung[..2000] : noiDung.Trim()),
                NguoiThucHien = nguoiThucHien,
                VaiTro = vaiTro,
                NgayTao = DateTime.Now
            });
        }
    }
}
