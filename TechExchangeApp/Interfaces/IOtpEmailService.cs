namespace TechExchangeApp.Interfaces
{
    public interface IOtpEmailService
    {
        /// <summary>Gửi mã OTP ký qua email.</summary>
        /// <param name="documentName">Tên văn bản đang ký, ví dụ "hợp đồng"; hiện ở tiêu đề thư và nhật ký gửi email.</param>
        Task SendOtpAsync(string? toEmail, string fullName, string otp, string role, int projectId, string documentName);
    }
}
