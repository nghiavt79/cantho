namespace TechExchangeApp.ViewModel
{
    public class OcopOrderVm
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public int? RequestProductType { get; set; }
        public string ProductName { get; set; } = "";
        public string? GiaThamKhao { get; set; }
        public string HoTen { get; set; } = "";
        public string DienThoai { get; set; } = "";
        public string DiaChiGiao { get; set; } = "";
        public int SoLuong { get; set; }
        public string? GhiChu { get; set; }
        public int StatusId { get; set; }
        public int HinhThucThanhToan { get; set; }
        public DateTime NgayTao { get; set; }
        public string? SoTaiKhoan { get; set; }
        public string? TenNganHang { get; set; }
        public string? ChuTaiKhoan { get; set; }
        public decimal? GiaTriDon { get; set; }
        public int TrangThaiThanhToan { get; set; }
        public DateTime? NgayThanhToan { get; set; }
        /// <summary>Đơn đang có khiếu nại / đổi trả chưa đóng.</summary>
        public bool CoKhieuNaiMo { get; set; }
        public string MaDon => TechExchangeApp.Entities.OcopOrderRequest.FormatMaDon(Id, NgayTao);
    }
}
