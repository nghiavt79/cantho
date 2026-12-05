using TechExchangeApp.Entities;

namespace TechExchangeApp.Helpers
{
    /// <summary>
    /// Tin tìm mua công nghệ (ContentsYeuCau) còn tiếp nhận – L11.
    /// Ẩn khỏi danh sách công khai tin có Trạng thái nhu cầu = 3 (Đã kết thúc) hoặc đã quá Hạn tiếp nhận.
    /// Trang chi tiết vẫn mở được (hiện nhãn trạng thái).
    /// </summary>
    public static class TinTimMuaHelper
    {
        public const int TrangThaiDaKetThuc = 3;

        public static IQueryable<ContentsYeuCau> WhereDangTiepNhan(this IQueryable<ContentsYeuCau> query)
        {
            var homNay = DateTime.Today;
            return query.Where(x => (x.TrangThaiNhuCau ?? 0) != TrangThaiDaKetThuc
                && (x.HanTiepNhan == null || x.HanTiepNhan >= homNay));
        }
    }
}
