using System.ComponentModel.DataAnnotations;

namespace TechExchangeApp.ViewModel
{
    public class RegisterViewModel
    {
        [Required(ErrorMessage = "Vui lòng nhập tên đăng nhập")]
        // AD02: chỉ chữ không dấu, số và . _ - @ (chặn dấu nháy, ký tự HTML)
        [RegularExpression(@"^\s*[A-Za-z0-9._@-]{3,50}\s*$", ErrorMessage = "Tên đăng nhập 3–50 ký tự, chỉ gồm chữ không dấu, số và các ký tự . _ - @")]
        public string UserName { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng nhập họ tên")]
        public string FullName { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng nhập Email")]
        [EmailAddress(ErrorMessage = "Email không hợp lệ")]
        public string Email { get; set; } = null!;

        [Required(ErrorMessage = "Vui lòng nhập mật khẩu")]
        [StrongPassword]
        [DataType(DataType.Password)]
        public string Password { get; set; } = null!;

        [DataType(DataType.Password)]
        [Display(Name = "Nhập lại mật khẩu")]
        [Compare("Password", ErrorMessage = "Mật khẩu không khớp")]
        public string ConfirmPassword { get; set; } = null!;

        public string? PhoneNumber { get; set; }

        /// <summary>Đồng ý điều khoản xử lý dữ liệu cá nhân (HSMT 2.11) — bắt buộc.</summary>
        [Range(typeof(bool), "true", "true", ErrorMessage = "Vui lòng đồng ý điều khoản xử lý dữ liệu cá nhân / Please accept the personal data terms")]
        public bool AgreeTerms { get; set; }

        /// <summary>Đáp án câu kiểm tra người thật (L05) — kiểm ở controller bằng RegisterCaptcha.</summary>
        public string? CaptchaAnswer { get; set; }
    }
}
