using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Enums;
using TechExchangeApp.Services.EContracts;

namespace TechExchangeApp.BackgroundServices
{
    /// <summary>
    /// Định kỳ 10 phút đọc trạng thái các hợp đồng đang ký trên eContract MobiFone (chỉ gọi API đọc).
    /// Vẫn chạy khi ECONTRACT_ENABLED = 0 để đối soát hợp đồng đã phát hành; không có hợp đồng eContract thì không gọi API.
    /// </summary>
    public class EContractSyncBackgroundService : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(10);
        private const int BatchSize = 20;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<EContractSyncBackgroundService> _logger;

        public EContractSyncBackgroundService(IServiceScopeFactory scopeFactory, ILogger<EContractSyncBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            try { await Task.Delay(TimeSpan.FromMinutes(2), stoppingToken); }
            catch (OperationCanceledException) { return; }

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    var ids = await db.ProjectContracts.AsNoTracking()
                        .Where(c => c.IsActive && c.SigningProvider == EContractConstants.ProviderName
                                    && (c.IntegrationState == (int)EContractIntegrationState.Processing
                                        || c.IntegrationState == (int)EContractIntegrationState.Unknown))
                        .OrderBy(c => c.EContractSyncedAt)
                        .Select(c => c.Id)
                        .Take(BatchSize)
                        .ToListAsync(stoppingToken);

                    foreach (var id in ids)
                    {
                        // Mỗi hợp đồng một scope riêng để lỗi của hợp đồng này không ảnh hưởng hợp đồng khác
                        using var itemScope = _scopeFactory.CreateScope();
                        try
                        {
                            await itemScope.ServiceProvider.GetRequiredService<IEContractSigningService>()
                                .SyncAsync(id, null, stoppingToken);
                        }
                        catch (Exception ex) when (ex is not OperationCanceledException)
                        {
                            _logger.LogWarning(ex, "[EContractSync] Hợp đồng {Id} đồng bộ lỗi, thử lại lần sau.", id);
                        }
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    try { _logger.LogWarning(ex, "[EContractSync] Quét định kỳ lỗi, thử lại sau."); } catch { }
                }

                try { await Task.Delay(Interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }
}
