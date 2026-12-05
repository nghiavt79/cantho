using System.Net;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;

namespace TechExchangeApp.Helpers
{
    /// <summary>
    /// Dịch vụ tư vấn chuyên sâu của chuyên gia (N08).
    /// - Mã + tên dịch vụ lưu ở bảng NhaTuVanDichVu, gắn với bản gốc tiếng Việt (OriginalId ?? TuVanId).
    /// - Ô NhaTuVan.DichVu chỉ chứa đoạn mô tả dịch vụ bằng chữ.
    /// </summary>
    public static class NhaTuVanDichVuHelper
    {
        /// <summary>Category.ParentId của danh mục dịch vụ tư vấn.</summary>
        public const int DichVuParentId = 2;

        public static int RootId(NhaTuVan e) => e.OriginalId ?? e.TuVanId;

        public static List<int> ParseIds(string? value) =>
            (value ?? "")
                .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(s => int.TryParse(s, out var n) ? n : 0)
                .Where(n => n > 0)
                .Distinct()
                .ToList();

        /// <summary>Chuỗi chỉ gồm mã số (dạng cũ "24;28" hoặc ";28;") – không phải mô tả bằng chữ.</summary>
        public static bool IsIdList(string? value) =>
            !string.IsNullOrWhiteSpace(value) && value.All(c => char.IsDigit(c) || c == ';' || c == ' ');

        /// <summary>Đoạn mô tả bằng chữ (bỏ qua nếu ô còn chứa mã số kiểu cũ).</summary>
        public static string? MoTa(string? dichVu) =>
            string.IsNullOrWhiteSpace(dichVu) || IsIdList(dichVu) ? null : dichVu.Trim();

        public static async Task<string> GetIdStringAsync(AppDbContext db, int rootId)
        {
            var ids = await db.NhaTuVanDichVus.AsNoTracking()
                .Where(d => d.TuVanId == rootId)
                .Select(d => d.DichVuId)
                .ToListAsync();
            return string.Join(";", ids);
        }

        /// <summary>Ghi lại danh sách dịch vụ (mã + tên) cho chuyên gia. Người gọi tự SaveChanges.</summary>
        public static async Task ReplaceAsync(AppDbContext db, int rootId, string? idString)
        {
            var ids = ParseIds(idString);
            var cats = await db.Categories.AsNoTracking()
                .Where(c => c.ParentId == DichVuParentId && c.LanguageId == 1 && ids.Contains(c.CatId))
                .Select(c => new { c.CatId, c.Title })
                .ToListAsync();

            var old = await db.NhaTuVanDichVus.Where(d => d.TuVanId == rootId).ToListAsync();
            db.NhaTuVanDichVus.RemoveRange(old);
            foreach (var c in cats)
                db.NhaTuVanDichVus.Add(new NhaTuVanDichVu { TuVanId = rootId, DichVuId = c.CatId, TenDichVu = c.Title ?? "" });
        }

        /// <summary>Lọc chuyên gia theo mã dịch vụ.</summary>
        public static IQueryable<NhaTuVan> WhereDichVu(this IQueryable<NhaTuVan> query, AppDbContext db, int dichVuId) =>
            query.Where(x => db.NhaTuVanDichVus.Any(d => d.TuVanId == (x.OriginalId ?? x.TuVanId) && d.DichVuId == dichVuId));

        /// <summary>Tên dịch vụ đã chọn (tiếng Anh lấy Category.TitleEn nếu có).</summary>
        public static Dictionary<int, List<string>> GetNames(AppDbContext db, IEnumerable<int> rootIds, bool isEn)
        {
            var ids = rootIds.Distinct().ToList();
            var rows = (from d in db.NhaTuVanDichVus.AsNoTracking()
                        where ids.Contains(d.TuVanId)
                        join c in db.Categories.AsNoTracking() on d.DichVuId equals c.CatId into cj
                        from c in cj.DefaultIfEmpty()
                        orderby d.TuVanId, c.Sort
                        select new { d.TuVanId, d.TenDichVu, TitleEn = c != null ? c.TitleEn : null })
                       .ToList();

            return rows
                .GroupBy(r => r.TuVanId)
                .ToDictionary(g => g.Key, g => g
                    .Select(r => isEn && !string.IsNullOrWhiteSpace(r.TitleEn) ? r.TitleEn! : r.TenDichVu)
                    .ToList());
        }

        public static List<string> GetNames(AppDbContext db, int rootId, bool isEn) =>
            GetNames(db, new[] { rootId }, isEn).TryGetValue(rootId, out var names) ? names : new List<string>();

        /// <summary>Khối "Dịch vụ tư vấn chuyên sâu" ở trang chi tiết: tên dịch vụ, rồi đoạn mô tả.</summary>
        public static string BuildDetailHtml(IEnumerable<string> names, string? dichVu, string separator = ", ")
        {
            var parts = new List<string>();
            var nameText = string.Join(separator, names.Select(WebUtility.HtmlEncode));
            if (!string.IsNullOrEmpty(nameText)) parts.Add(nameText);
            var moTa = MoTa(dichVu);
            if (moTa != null) parts.Add(WebUtility.HtmlEncode(moTa));
            return string.Join("<br>", parts);
        }
    }
}
