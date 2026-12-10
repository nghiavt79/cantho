using TechExchangeApp.Data;
using TechExchangeApp.Entities;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Ghi nhật ký đăng nhập, đăng xuất vào bảng Logs (lưu vết truy cập – tiêu chí an ninh mạng PL VII TT41).
    /// EventID dùng chung danh mục trang CMS "Nhật ký": 4 = Đăng nhập, 5 = Đăng xuất, 7 = Đăng nhập không thành công.
    /// </summary>
    public static class LoginAuditLog
    {
        public const int EventLogin = SystemLog.Login;
        public const int EventLogout = SystemLog.Logout;
        public const int EventLoginFailed = SystemLog.LoginFailed;
        // Thao tác ở trang người dùng dùng chung danh mục sự kiện với CMS
        public const int EventAdd = SystemLog.Add;
        public const int EventUpdate = SystemLog.Update;
        public const int EventDelete = SystemLog.Delete;

        public static async Task WriteAsync(AppDbContext context, HttpContext httpContext, string? userName, int eventId, string content)
        {
            try
            {
                context.Logs.Add(SystemLog.Build(httpContext, eventId, content, userName ?? ""));
                await context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Không để lỗi ghi nhật ký làm hỏng việc đăng nhập
                httpContext.RequestServices.GetService<ILogger<AppDbContext>>()
                    ?.LogWarning(ex, "Không ghi được nhật ký đăng nhập ({EventId}) cho {UserName}", eventId, userName);
            }
        }
    }
}
