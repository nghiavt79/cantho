using Microsoft.AspNetCore.Http;

namespace TechExchangeApp.Helpers
{
    /// <summary>
    /// Câu kiểm tra người thật (phép tính) cho form đăng ký — L05, phản hồi đào tạo 01/12/2026.
    /// Đáp án lưu trong Session, dùng một lần: kiểm xong (đúng hay sai) đều xóa, phải lấy câu mới.
    /// </summary>
    public static class RegisterCaptcha
    {
        private const string SessionKey = "RegisterCaptchaAnswer";

        public static string NewQuestion(HttpContext ctx)
        {
            int a = Random.Shared.Next(2, 12);
            int b = Random.Shared.Next(1, 10);
            bool add = Random.Shared.Next(0, 2) == 0;
            int answer = add ? a + b : Math.Max(a, b) - Math.Min(a, b);
            string question = add ? $"{a} + {b}" : $"{Math.Max(a, b)} - {Math.Min(a, b)}";
            ctx.Session.SetString(SessionKey, answer.ToString());
            return question;
        }

        public static bool Check(HttpContext ctx, string? userAnswer)
        {
            var expected = ctx.Session.GetString(SessionKey);
            ctx.Session.Remove(SessionKey);
            return !string.IsNullOrEmpty(expected) && (userAnswer?.Trim() ?? "") == expected;
        }
    }
}
