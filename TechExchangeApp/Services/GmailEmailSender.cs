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
        private readonly IHttpContextAccessor _http;
        private readonly ILogger<GmailEmailSender> _logger;

        // EventID dùng chung danh mục trang CMS "Nhật ký"
        public const int EventSent    = 9;  // máy chủ thư đã nhận (chưa chắc đã vào hộp thư người nhận)
        public const int EventFailed  = 10;
        public const int EventSkipped = 11; // không gửi vì kênh email đang tắt

        public GmailEmailSender(ISystemParameterService @params, IServiceScopeFactory scopeFactory,
            IHttpContextAccessor http, ILogger<GmailEmailSender> logger)
        {
            _params = @params;
            _scopeFactory = scopeFactory;
            _http = http;
            _logger = logger;
        }

        public async Task SendAsync(string? to, string subject, string body, string source, bool isHtml = true, int? projectId = null)
        {
            var log = new EmailLogInfo();
            var actor = GetActor();
            var eventId = EventFailed;
            var watch = Stopwatch.StartNew();
            try
            {
                log.Detail = await SendCoreAsync(to, subject, body, isHtml, log);
                eventId = EventSent;
            }
            catch (Exception ex)
            {
                log.Reason = DescribeError(ex);
                log.Detail = ex is EmailSendException ? null : $"{ex.GetType().Name}: {ex.Message}";
                _logger.LogWarning(ex, "[Email] {Source} to {To} failed: {Error}", source, to, ex.Message);
                throw new EmailSendException($"Không gửi được email: {log.Reason}", ex);
            }
            finally
            {
                var parts = new List<string> { eventId == EventSent ? "Máy chủ thư đã nhận" : $"Lý do: {log.Reason}" };
                if (!string.IsNullOrEmpty(log.Detail)) parts.Add($"Phản hồi: {Trunc(log.Detail, 800)}");
                if (log.Attempts > 0) parts.Add($"{log.Attempts} lần thử, {watch.Elapsed.TotalSeconds:0.0} giây");
                if (!string.IsNullOrEmpty(log.MessageId)) parts.Add($"Message-ID: {log.MessageId}");
                await WriteLogAsync(eventId, actor, source, to, subject, projectId, string.Join(" | ", parts));
            }
        }

        public Task LogSkippedAsync(string? to, string? subject, string source, string reason, int? projectId = null) =>
            WriteLogAsync(EventSkipped, GetActor(), source, to, subject, projectId, $"Lý do: {reason}");

        private async Task<string?> SendCoreAsync(string? to, string subject, string body, bool isHtml, EmailLogInfo log)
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

        private sealed class EmailLogInfo
        {
            public string? Reason, Detail, MessageId;
            public int Attempts;
        }

        private sealed record Actor(string? UserName, string? Ip, string Domain);

        /// <summary>Lấy người thao tác trước khi gửi, vì gửi thư có thể lâu hơn yêu cầu web; tác vụ nền thì để trống.</summary>
        private Actor GetActor()
        {
            try
            {
                var ctx = _http.HttpContext;
                return new Actor(ctx?.User?.Identity?.Name, ctx?.Connection.RemoteIpAddress?.ToString(), ctx?.Request.Host.Value ?? "");
            }
            catch (ObjectDisposedException)
            {
                return new Actor(null, null, "");
            }
        }

        /// <summary>
        /// Ghi bảng Log (CMS > Nhật ký) bằng DbContext riêng để không lưu kèm dữ liệu dở dang của nơi gọi; lỗi ghi không làm hỏng việc gửi.
        /// Không ghi nội dung thư vì có thể chứa mã OTP, liên kết đặt lại mật khẩu.
        /// </summary>
        private async Task WriteLogAsync(int eventId, Actor actor, string source, string? to, string? subject, int? projectId, string result)
        {
            try
            {
                var content = $"[{source}] tới {(string.IsNullOrWhiteSpace(to) ? "(không có email)" : Trunc(to.Trim(), 200))}"
                    + (projectId.HasValue ? $" | Hồ sơ #{projectId}" : "")
                    + $" | Tiêu đề: {Trunc(subject, 300)} | {result}";

                using var scope = _scopeFactory.CreateScope();
                var config = scope.ServiceProvider.GetService<IConfiguration>();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                db.Logs.Add(new Log
                {
                    FunctionID = 0, // cột NOT NULL
                    ActTime = DateTime.Now,
                    EventID = eventId,
                    Content = Trunc(content, 2000),
                    ClientIP = Trunc(actor.Ip, 50),
                    UserName = Trunc(actor.UserName, 50) ?? "(hệ thống)",
                    Domain = Trunc(actor.Domain, 500) ?? "",
                    LanguageId = 1,
                    ParentId = 0,
                    SiteId = int.TryParse(config?["AppSettings:SiteId"], out var siteId) ? siteId : 1
                });
                await db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Email] Không ghi được nhật ký gửi email");
            }
        }

        private static string? Trunc(string? s, int max) => s == null || s.Length <= max ? s : s[..max];
    }
}
