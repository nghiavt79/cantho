using Microsoft.Extensions.Options;
using TechExchangeApp.Configuration;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    public class OtpEmailService : IOtpEmailService
    {
        private readonly IEmailSender _emailSender;
        private readonly OtpSettings _otp;

        public OtpEmailService(
            IEmailSender emailSender,
            IOptions<OtpSettings> otpSettings)
        {
            _emailSender = emailSender;
            _otp         = otpSettings.Value;
        }

        public async Task SendOtpAsync(string? toEmail, string fullName, string otp, string role, int projectId, string documentName)
        {
            // OTP là thư bắt buộc để ký nên luôn gửi, không phụ thuộc NOTIFICATION_ENABLE_EMAIL (cờ này chỉ tắt thư thông báo)
            var subject = $"[Sàn giao dịch công nghệ Cần Thơ] Mã OTP ký {documentName} - Dự án #{projectId}";
            var body = $@"
<div style='font-family:Arial,sans-serif;max-width:480px;margin:auto;border:1px solid #e0e0e0;border-radius:8px;overflow:hidden'>
  <div style='background:#1a73e8;padding:20px;text-align:center'>
    <h2 style='color:white;margin:0'>Sàn giao dịch công nghệ Cần Thơ – Mã OTP ký {documentName}</h2>
  </div>
  <div style='padding:24px'>
    <p>Xin chào <strong>{fullName}</strong>,</p>
    <p>Bạn đang ký {documentName} với vai trò <strong>{role}</strong> cho <strong>Dự án #{projectId}</strong>.</p>
    <p>Mã OTP của bạn:</p>
    <div style='text-align:center;margin:24px 0'>
      <span style='font-size:36px;font-weight:bold;letter-spacing:8px;color:#1a73e8;background:#f0f4ff;padding:12px 24px;border-radius:8px'>{otp}</span>
    </div>
    <p style='color:#d32f2f'><strong>⚠ Mã này có hiệu lực trong {_otp.NegotiationOtpExpirySeconds / 60} phút.</strong> Không chia sẻ mã này với bất kỳ ai.</p>
    <hr style='border:none;border-top:1px solid #e0e0e0;margin:20px 0'/>
    <p style='color:#888;font-size:12px'>Nếu bạn không yêu cầu mã này, vui lòng bỏ qua email này.</p>
  </div>
</div>";

            await _emailSender.SendAsync(toEmail, subject, body, $"OTP ký {documentName}", projectId: projectId > 0 ? projectId : null);
        }
    }
}
