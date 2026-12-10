using Microsoft.AspNetCore.DataProtection;

namespace TechExchangeApp.Infrastructure
{
    /// <summary>
    /// Lưu khóa mã hóa cookie đăng nhập vào App_Data/keys để khởi động lại app pool không làm mọi người dùng bị đăng xuất.
    /// </summary>
    public static class LoginKeyStore
    {
        /// <returns>false nếu thư mục không ghi được: giữ cách lưu mặc định để trang vẫn đăng nhập được.</returns>
        public static bool TryUse(IServiceCollection services, string contentRoot)
        {
            var dir = Path.Combine(contentRoot, "App_Data", "keys");
            try
            {
                Directory.CreateDirectory(dir);
                var probe = Path.Combine(dir, $"{Guid.NewGuid():N}.tmp");
                File.WriteAllText(probe, "");
                File.Delete(probe);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return false;
            }

            var dataProtection = services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(dir));
            // Khóa được Windows mã hóa theo máy chủ, chép sang máy khác không dùng được
            if (OperatingSystem.IsWindows()) dataProtection.ProtectKeysWithDpapi(protectToLocalMachine: true);
            return true;
        }
    }
}
