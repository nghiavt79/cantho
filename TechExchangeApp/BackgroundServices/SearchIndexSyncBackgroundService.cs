using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;

namespace TechExchangeApp.BackgroundServices
{
    /// <summary>
    /// Rà lại chỉ mục tìm kiếm định kỳ theo SEARCH_INDEX_SYNC_MINUTES (mặc định 5 phút, 0 = tắt), để bắt các thay đổi
    /// không đi qua màn hình lưu. Lưu từng mục đã cập nhật ngay (ProductPublishSync, SearchIndexSync). Lỗi chỉ ghi log.
    /// </summary>
    public class SearchIndexSyncBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<SearchIndexSyncBackgroundService> _logger;

        public SearchIndexSyncBackgroundService(IServiceScopeFactory scopeFactory, ILogger<SearchIndexSyncBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            var lastRun = DateTime.MinValue;
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

                    using var scope = _scopeFactory.CreateScope();
                    var minutes = await scope.ServiceProvider.GetRequiredService<ISystemParameterService>()
                        .GetIntAsync(ParameterKeys.SearchIndexSyncMinutes, 5);
                    if (minutes <= 0 || DateTime.UtcNow - lastRun < TimeSpan.FromMinutes(minutes)) continue;

                    lastRun = DateTime.UtcNow;
                    var r = await SearchIndexSync.RunAsync(scope.ServiceProvider.GetRequiredService<AppDbContext>(), stoppingToken);
                    if (r.Total > 0)
                        _logger.LogInformation("[SearchIndexSync] Xóa {D}, sửa {U}, thêm {I} dòng chỉ mục tìm kiếm", r.Deleted, r.Updated, r.Inserted);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    try { _logger.LogWarning(ex, "[SearchIndexSync] Lỗi, thử lại ở chu kỳ sau."); } catch { }
                }
            }
        }
    }
}
