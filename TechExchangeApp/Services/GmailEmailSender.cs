using System.Diagnostics;
using System.Net.Sockets;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    public class GmailEmailSender : IEmailSender
    {
        private readonly ISystemParameterService _params;
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<GmailEmailSender> _logger;

        public GmailEmailSender(ISystemParameterService @params, IServiceScopeFactory scopeFactory, ILogger<GmailEmailSender> logger)
        {
            _params = @params;
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        public async Task SendAsync(string? to, string subject, string body, string source, bool isHtml = true, int? projectId = null)
        {
            var log = new EmailLog { Source = source, ToEmail = to, Subject = subject, ProjectId = projectId };
            var watch = Stopwatch.StartNew();
            try
            {
                log.Detail = await SendCoreAsync(to, subject, body, isHtml, log);
                log.Status = EmailLog.Accepted;
            }
            catch (Exception ex)
            {
                log.Status = EmailLog.Failed;
                log.Reason = DescribeError(ex);
                log.Detail = ex is EmailSendException ? null : $"{ex.GetType().Name}: {ex.Message}";
                _logger.LogWarning(ex, "[Email] {Source} to {To} failed: {Error}", source, to, ex.Message);
                throw new EmailSendException($"Không gửi được email: {log.Reason}", ex);
            }
            finally
            {
                log.DurationMs = (int)watch.ElapsedMilliseconds;
                await WriteLogAsync(log);
            }
        }

        public Task LogSkippedAsync(string? to, string? subject, string source, string reason, int? projectId = null) =>
            WriteLogAsync(new EmailLog
            {
                Source = source, ToEmail = to, Subject = subject, ProjectId = projectId,
                Status = EmailLog.Skipped, Reason = reason
            });

        private async Task<string?> SendCoreAsync(string? to, string subject, string body, bool isHtml, EmailLog log)
        {
            if (string.IsNullOrWhiteSpace(to))
                throw new EmailSendException("Tài khoản nhận chưa có địa chỉ email.");

            var host        = await _params.GetAsync(ParameterKeys.SmtpHost)        ?? "smtp.gmail.com";
            var port        = await _params.GetIntAsync(ParameterKeys.SmtpPort, 587);
            var email       = await _params.GetRequiredAsync(ParameterKeys.SmtpEmail);
            var password    = await _params.GetRequiredAsync(ParameterKeys.SmtpPassword);
            var displayName = await _params.GetAsync(ParameterKeys.SmtpDisplayName) ?? "Sàn giao dịch công nghệ Cần Thơ";
            var maxRetry    = Math.Max(1, await _params.GetIntAsync(ParameterKeys.SmtpMaxRetry, 3));
            var retryDelay  = await _params.GetIntAsync(ParameterKeys.SmtpRetryDelaySeconds, 5);
            var skipCert    = await _params.GetBoolAsync(ParameterKeys.SmtpSkipCertCheck, false);

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(displayName, email));
            message.To.Add(MailboxAddress.Parse(to.Trim()));
            message.Subject = subject;
            log.MessageId = message.MessageId;

            var builder = new BodyBuilder();
            if (isHtml) builder.HtmlBody = body;
            else        builder.TextBody = body;
            message.Body = builder.ToMessageBody();

            for (int attempt = 1; ; attempt++)
            {
                log.Attempts = attempt;
                try
                {
                    using var client = new SmtpClient();
                    if (skipCert)
                        client.ServerCertificateValidationCallback = (s, c, h, e) => true;
                    // Cổng 465 dùng SSL ngay khi kết nối, các cổng khác dùng STARTTLS
                    await client.ConnectAsync(host, port, port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls);
                    await client.AuthenticateAsync(email, password);
                    var response = await client.SendAsync(message);
                    // Thư đã được nhận: lỗi khi ngắt kết nối không được làm gửi lại lần nữa
                    try { await client.DisconnectAsync(true); } catch { }

                    _logger.LogInformation(
                        "[Email] Sent to {To} | Subject: {Subject} | Attempt: {Attempt}",
                        to, subject, attempt);
                    return response;
                }
                catch (Exception ex) when (attempt < maxRetry)
                {
                    _logger.LogWarning(
                        "[Email] Attempt {Attempt}/{Max} failed for {To}: {Error}",
                        attempt, maxRetry, to, ex.Message);
                    await Task.Delay(TimeSpan.FromSeconds(retryDelay));
                }
            }
        }

        private static string DescribeError(Exception ex) => ex switch
        {
            EmailSendException       => ex.Message,
            ParseException           => "Địa chỉ email người nhận không hợp lệ.",
            AuthenticationException  => "Máy chủ thư từ chối đăng nhập (kiểm tra SMTP_EMAIL, SMTP_PASSWORD).",
            SslHandshakeException    => "Lỗi chứng chỉ bảo mật của máy chủ thư (kiểm tra SMTP_PORT, SMTP_SKIP_CERT_CHECK).",
            SmtpCommandException { ErrorCode: SmtpErrorCode.RecipientNotAccepted } => "Máy chủ thư không chấp nhận địa chỉ người nhận.",
            SmtpCommandException { ErrorCode: SmtpErrorCode.SenderNotAccepted }    => "Máy chủ thư không chấp nhận địa chỉ người gửi (kiểm tra SMTP_EMAIL).",
            SmtpCommandException     => "Máy chủ thư từ chối thư.",
            SocketException or IOException or TimeoutException or OperationCanceledException or SmtpProtocolException
                                     => "Không kết nối được máy chủ thư (kiểm tra SMTP_HOST, SMTP_PORT).",
            InvalidOperationException => "Thiếu cấu hình máy chủ thư trong Tham số hệ thống (nhóm SMTP).",
            _                        => "Lỗi khi gửi thư."
        };

        /// <summary>Ghi nhật ký bằng DbContext riêng để không lưu kèm dữ liệu dở dang của nơi gọi; lỗi ghi không làm hỏng việc gửi.</summary>
        private async Task WriteLogAsync(EmailLog log)
        {
            try
            {
                log.Source    = Trunc(log.Source, 100)!;
                log.ToEmail   = Trunc(log.ToEmail, 500);
                log.Subject   = Trunc(log.Subject, 500);
                log.Reason    = Trunc(log.Reason, 500);
                log.Detail    = Trunc(log.Detail, 2000);
                log.MessageId = Trunc(log.MessageId, 255);

                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.EmailLogs.Add(log);
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Email] Không ghi được nhật ký gửi email (đã chạy Scripts/add-email-logs.sql chưa?)");
            }
        }

        private static string? Trunc(string? s, int max) => s == null || s.Length <= max ? s : s[..max];
    }
}
