using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.BackgroundServices
{
    /// <summary>
    /// Tự xóa hội thoại trợ lý AI quá hạn lưu (tham số AI_CHAT_RETENTION_DAYS, 0 = không xóa).
    /// Chạy 6 giờ một lần; phiên có tin cuối (hoặc ngày tạo) cũ hơn số ngày quy định thì xóa cả phiên và tin nhắn.
    /// Phiếu liên hệ người dùng để lại (mục Góp ý trong CMS) không bị xóa.
    /// </summary>
    public class AiChatRetentionBackgroundService : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromHours(6);
        private const int BatchSize = 500;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<AiChatRetentionBackgroundService> _logger;

        public AiChatRetentionBackgroundService(IServiceScopeFactory scopeFactory, ILogger<AiChatRetentionBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var removed = await RunOnceAsync(scope.ServiceProvider, DateTime.Now, stoppingToken);
                    if (removed > 0) _logger.LogInformation("[AiChatRetention] Đã xóa {N} phiên hội thoại AI quá hạn lưu", removed);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    try { _logger.LogWarning(ex, "[AiChatRetention] Lỗi, thử lại ở chu kỳ sau."); } catch { }
                }

                try { await Task.Delay(Interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        /// <summary>Một lượt xóa; trả về số phiên đã xóa.</summary>
        public static async Task<int> RunOnceAsync(IServiceProvider sp, DateTime now, CancellationToken ct = default)
        {
            var parameters = sp.GetRequiredService<ISystemParameterService>();
            var days = await parameters.GetIntAsync(ParameterKeys.AiChatRetentionDays, 0);
            if (days <= 0) return 0;

            var db = sp.GetRequiredService<AppDbContext>();
            var cutoff = now.AddDays(-days);
            var total = 0;
            while (!ct.IsCancellationRequested)
            {
                var sessions = await db.AiChatSessions
                    .Where(s => (s.LastMessageAt ?? s.CreatedAt) < cutoff)
                    .OrderBy(s => s.Id).Take(BatchSize).ToListAsync(ct);
                if (sessions.Count == 0) break;

                var ids = sessions.Select(s => s.Id).ToList();
                db.AiChatMessages.RemoveRange(await db.AiChatMessages.Where(m => ids.Contains(m.SessionId)).ToListAsync(ct));
                db.AiChatSessions.RemoveRange(sessions);
                await db.SaveChangesAsync(ct);
                db.ChangeTracker.Clear();
                total += sessions.Count;
                if (sessions.Count < BatchSize) break;
            }
            return total;
        }
    }
}
