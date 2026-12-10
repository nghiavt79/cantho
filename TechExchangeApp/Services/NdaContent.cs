using Microsoft.EntityFrameworkCore;
using System.Text;
using TechExchangeApp.Data;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    /// <summary>Nội dung thỏa thuận bảo mật (NDA) của một hồ sơ: bên mua và nhà cung ứng cùng dùng một nguồn.</summary>
    public static class NdaContent
    {
        public const string DefaultSeller = "Trung tâm Thông tin, Thống kê và Ứng dụng tiến bộ khoa học công nghệ";

        public record Info(string Html, bool IsProductNda, string SellerName);

        /// <summary>Nội dung nhà cung ứng nhập khi đăng sản phẩm; để trống thì dùng mẫu chuẩn của Sàn.</summary>
        public static async Task<Info> GetAsync(AppDbContext context, string webRootPath, int projectId)
        {
            string? productNda = null;
            var seller = DefaultSeller;

            var tech = await context.TechTransferRequests.AsNoTracking()
                .Where(t => t.ProjectId == projectId)
                .Select(t => new { t.FromId, t.TypeData })
                .FirstOrDefaultAsync();
            if (tech?.FromId != null && (tech.TypeData ?? 1) == 1)
            {
                var product = await context.SanPhamCNTBs.AsNoTracking()
                    .Where(p => p.ID == tech.FromId.Value)
                    .Select(p => new { p.NDAContent, p.NCUId, p.OwnerType, p.HoTen })
                    .FirstOrDefaultAsync();
                if (product != null)
                {
                    productNda = product.NDAContent;

                    // Chủ sở hữu là cá nhân (OwnerType = 2) thì lấy họ tên, còn lại lấy nhà cung ứng của sản phẩm
                    var supplier = product.NCUId == null ? null : await context.NhaCungUngs.AsNoTracking()
                        .Where(n => n.CungUngId == product.NCUId.Value)
                        .Select(n => n.FullName)
                        .FirstOrDefaultAsync();
                    var name = product.OwnerType == 2
                        ? FirstText(product.HoTen, supplier)
                        : FirstText(supplier, product.HoTen);
                    if (name != null) seller = name.Length > 200 ? name[..200] : name;
                }
            }

            if (!string.IsNullOrWhiteSpace(productNda)) return new Info(productNda, true, seller);

            var path = Path.Combine(webRootPath, "templates", "nda-standard.html");
            return new Info(File.Exists(path) ? await File.ReadAllTextAsync(path) : "", false, seller);
        }

        /// <summary>Ghi nhận một bên đã ký NDA, lưu lại đúng nội dung đã ký kèm mã băm.</summary>
        public static async Task SignAsync(IESignGateway gateway, int projectId, int userId, string role,
            string benA, string benB, string html, HttpContext http)
        {
            var doc = await gateway.CreateDocumentAsync(projectId, 1, $"NDA - Project {projectId} - {role} {userId}", userId);
            // Lưu đuôi .txt để trình duyệt không chạy nội dung HTML do nhà cung ứng nhập
            var text = $"Bên A (Bên Mua): {benA}\r\nBên B (Bên Bán): {benB}\r\n\r\n{html}";
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(text)))
                await gateway.UploadDocumentAsync(doc.Id, stream, "nda.txt");
            await gateway.SignDocumentAsync(doc.Id, userId, role,
                http.Connection.RemoteIpAddress?.ToString(), http.Request.Headers.UserAgent.ToString());
        }

        private static string? FirstText(params string?[] values)
            => values.FirstOrDefault(v => !string.IsNullOrWhiteSpace(v))?.Trim();
    }
}
