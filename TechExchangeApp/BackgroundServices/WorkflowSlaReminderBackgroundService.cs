using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Enums;
using TechExchangeApp.Services;

namespace TechExchangeApp.BackgroundServices
{
    /// <summary>
    /// Nhắc hồ sơ quá hạn phản hồi (tham số WORKFLOW_SLA_HOURS). Mỗi ngày một lần, từ 8 giờ sáng:
    /// hồ sơ có bước đang chờ đã quá hạn thì gửi email cho bên mua, bên bán của hồ sơ
    /// và danh sách email admin (WORKFLOW_ADMIN_EMAILS). Mỗi hồ sơ nhắc tối đa một lần mỗi ngày.
    /// WORKFLOW_SLA_ENABLED tắt hoặc WORKFLOW_SLA_HOURS để trống thì không làm gì.
    /// </summary>
    public class WorkflowSlaReminderBackgroundService : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
        private const int SendFromHour = 8;

        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<WorkflowSlaReminderBackgroundService> _logger;

        public WorkflowSlaReminderBackgroundService(IServiceScopeFactory scopeFactory, ILogger<WorkflowSlaReminderBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (DateTime.Now.Hour >= SendFromHour)
                    {
                        using var scope = _scopeFactory.CreateScope();
                        var sent = await RunOnceAsync(scope.ServiceProvider, DateTime.Now, stoppingToken);
                        if (sent > 0) _logger.LogInformation("[SlaReminder] Đã nhắc {N} hồ sơ quá hạn phản hồi", sent);
                    }
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
                catch (Exception ex)
                {
                    try { _logger.LogWarning(ex, "[SlaReminder] Lỗi, thử lại ở chu kỳ sau."); } catch { }
                }

                try { await Task.Delay(Interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        /// <summary>Một lượt quét; trả về số hồ sơ đã nhắc.</summary>
        public static async Task<int> RunOnceAsync(IServiceProvider sp, DateTime now, CancellationToken ct = default)
        {
            var db = sp.GetRequiredService<AppDbContext>();
            var sla = sp.GetRequiredService<IWorkflowSlaService>();
            var queue = sp.GetRequiredService<INotificationQueueService>();

            if ((await sla.GetSlaHoursAsync()).Count == 0) return 0;

            var projects = await db.Projects.AsNoTracking()
                .Where(p => p.StatusId != 3) // 3 = đã hoàn thành
                .Select(p => new { p.Id, p.ProjectCode, p.ProjectName, p.CreatedBy, p.SelectedSellerId })
                .ToListAsync(ct);
            if (projects.Count == 0) return 0;

            var overdue = (await sla.GetDeadlinesAsync(projects.Select(p => p.Id).ToList(), now))
                .Values.Where(d => d.IsOverdue).ToList();
            if (overdue.Count == 0) return 0;

            var todayUtc = now.Date.ToUniversalTime(); // Notifications.CreatedDate lưu giờ UTC
            var reminded = 0;

            foreach (var d in overdue)
            {
                var p = projects.First(x => x.Id == d.ProjectId);
                // H01: thông báo ghi tên bước, không ghi số bước (hệ thống vẫn dùng số bước bên trong)
                var stepName = await db.ProjectSteps.AsNoTracking()
                    .Where(s => s.ProjectId == p.Id && s.StepNumber == d.StepNumber)
                    .Select(s => s.StepName).FirstOrDefaultAsync(ct) ?? "bước hiện tại";
                var title = $"Quá hạn phản hồi \"{stepName}\" – hồ sơ {p.ProjectCode}";

                var alreadyToday = await db.Notifications.AsNoTracking()
                    .AnyAsync(n => n.ProjectId == p.Id && n.Title == title && n.CreatedDate >= todayUtc, ct);
                if (alreadyToday) continue;

                var content = $"Hồ sơ {p.ProjectCode} – {p.ProjectName}: bước \"{stepName}\" "
                    + $"đã quá hạn phản hồi (hạn {d.SlaHours} giờ, đến {d.DueAt:dd/MM/yyyy HH:mm}). "
                    + "Đề nghị các bên vào hồ sơ để xử lý.";
                var url = $"/Project/Details/{p.Id}";

                // Bên mua, bên bán của hồ sơ
                var userIds = await db.ProjectMembers.AsNoTracking()
                    .Where(m => m.ProjectId == p.Id && m.IsActive && (m.Role == 1 || m.Role == 2))
                    .Select(m => m.UserId).ToListAsync(ct);
                if (p.CreatedBy.HasValue) userIds.Add(p.CreatedBy.Value);
                if (p.SelectedSellerId.HasValue) userIds.Add(p.SelectedSellerId.Value);

                foreach (var uid in userIds.Distinct())
                    await queue.QueueAsync(uid, p.Id, title, content, NotificationChannel.Email, url, copyToAdmins: false);

                await queue.QueueToAdminsAsync(p.Id, title, content, url);
                reminded++;
            }
            return reminded;
        }
    }
}
