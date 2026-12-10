using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Hàm ghi nhật ký chung của hệ thống (bảng Log, xem tại CMS > Nhật ký).
    /// Nơi cần ghi chỉ gọi: await SystemLog.WriteAsync(HttpContext, SystemLog.Update, "Sửa tin ...", "Posts");
    /// Thêm loại thao tác mới thì khai báo ở đây; bộ lọc CMS tự lấy theo.
    /// </summary>
    public static class SystemLog
    {
        public const int Add          = 1;
        public const int Update       = 2;
        public const int Delete       = 3;
        public const int Login        = 4;
        public const int Logout       = 5;
        public const int Download     = 6;
        public const int LoginFailed  = 7;
        public const int Denied       = 8;
        public const int SanKhcnSync  = 9;  // công cụ SanKHCNSync ghi thẳng vào CSDL
        public const int EmailFailed  = 10;
        public const int EmailSkipped = 11; // không gửi vì kênh email đang tắt
        public const int EmailSent    = 12; // máy chủ thư đã nhận (chưa chắc đã vào hộp thư người nhận)

        /// <summary>Danh mục loại thao tác, theo thứ tự hiện ở bộ lọc.</summary>
        public static readonly (int Id, string Name)[] Events =
        {
            (Add, "Thêm"), (Update, "Sửa"), (Delete, "Xóa"),
            (Login, "Đăng nhập"), (Logout, "Đăng xuất"), (Download, "Tải tệp"),
            (LoginFailed, "Đăng nhập không thành công"), (Denied, "Từ chối thao tác"),
            (EmailSent, "Gửi email"), (EmailFailed, "Gửi email không thành công"), (EmailSkipped, "Không gửi email"),
            (SanKhcnSync, "Đồng bộ Sàn KHCN")
        };

        public static string EventName(int? eventId) =>
            Events.FirstOrDefault(e => e.Id == eventId).Name ?? eventId?.ToString() ?? "";

        /// <summary>Dựng bản ghi, chưa lưu. Dùng khi phải lưu cùng thao tác chính; còn lại gọi WriteAsync.</summary>
        public static Log Build(HttpContext? http, int eventId, string content, string? userName = null)
        {
            return new Log
            {
                FunctionID = 0, // cột NOT NULL; 0 = không gắn chức năng CMS
                ActTime = DateTime.Now,
                EventID = eventId,
                Content = Trunc(content, 2000),
                ClientIP = Trunc(http?.Connection.RemoteIpAddress?.ToString(), 50),
                UserName = Trunc(userName?.Trim() ?? http?.User?.Identity?.Name, 50),
                Domain = Trunc(http?.Request.Host.Value, 500) ?? "",
                LanguageId = 1,
                ParentId = 0,
                SiteId = http == null ? null : GetSiteId(http.RequestServices)
            };
        }

        /// <summary>Ghi một dòng nhật ký. Gọi SAU khi thao tác chính đã lưu xong; lỗi ghi không làm hỏng thao tác chính.</summary>
        /// <param name="functionName">Tên chức năng trong bảng SysFunction, ví dụ "Posts"; bỏ trống nếu không thuộc chức năng CMS.</param>
        public static Task WriteAsync(HttpContext http, int eventId, string content, string? functionName = null, string? userName = null) =>
            SaveAsync(http.RequestServices.GetRequiredService<IServiceScopeFactory>(), Build(http, eventId, content, userName), functionName);

        /// <summary>Lưu bản ghi bằng DbContext riêng để không lưu kèm dữ liệu dở dang của nơi gọi.</summary>
        public static async Task SaveAsync(IServiceScopeFactory scopes, Log log, string? functionName = null)
        {
            using var scope = scopes.CreateScope();
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                if (functionName != null)
                    log.FunctionID = await db.SysFunctions.AsNoTracking()
                        .Where(f => f.FunctionName == functionName)
                        .Select(f => f.FunctionId).FirstOrDefaultAsync();
                log.SiteId ??= GetSiteId(scope.ServiceProvider);
                log.Content = Trunc(log.Content, 2000);
                db.Logs.Add(log);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                scope.ServiceProvider.GetService<ILogger<AppDbContext>>()
                    ?.LogWarning(ex, "Không ghi được nhật ký ({EventId}): {Content}", log.EventID, log.Content);
            }
        }

        private static int GetSiteId(IServiceProvider? services) =>
            int.TryParse(services?.GetService<IConfiguration>()?["AppSettings:SiteId"], out var id) ? id : 1;

        private static string? Trunc(string? s, int max) => s == null || s.Length <= max ? s : s[..max];
    }
}
