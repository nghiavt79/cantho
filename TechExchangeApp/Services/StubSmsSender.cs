using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// No-op SMS sender used when Twilio is not configured or not available.
    /// Logs the message instead of sending it.
    /// </summary>
    public class StubSmsSender : ISmsSender
    {
        private readonly ILogger<StubSmsSender> _logger;

        public StubSmsSender(ILogger<StubSmsSender> logger)
        {
            _logger = logger;
        }

        public Task<string?> SendAsync(string to, string message, string? smsId = null)
        {
            // Che mã OTP 6 số, không để lộ trong nhật ký
            _logger.LogInformation("[SMS-STUB] Would send to {To}: {Message}", to,
                System.Text.RegularExpressions.Regex.Replace(message, @"\b\d{6}\b", "******"));
            return Task.FromResult<string?>(null);
        }
    }
}
