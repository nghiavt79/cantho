using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    /// <summary>Hạn phản hồi của bước đang chờ xử lý trong một hồ sơ giao dịch.</summary>
    public class StepDeadline
    {
        public int ProjectId { get; set; }
        public int StepNumber { get; set; }
        public int SlaHours { get; set; }
        /// <summary>Mốc bắt đầu tính hạn: lần chuyển bước gần nhất (hoặc ngày tạo hồ sơ).</summary>
        public DateTime StartedAt { get; set; }
        public DateTime DueAt { get; set; }
        public bool IsOverdue { get; set; }
    }

    public interface IWorkflowSlaService
    {
        /// <summary>Hạn từng bước theo tham số WORKFLOW_SLA_HOURS ("bước:giờ;..."). Rỗng hoặc WORKFLOW_SLA_ENABLED tắt = không bước nào có hạn.</summary>
        Task<Dictionary<int, int>> GetSlaHoursAsync();

        /// <summary>Hạn phản hồi của bước đang chờ cho từng hồ sơ; hồ sơ đã xong hoặc bước không có hạn thì không có trong kết quả.</summary>
        Task<Dictionary<int, StepDeadline>> GetDeadlinesAsync(IReadOnlyCollection<int> projectIds, DateTime now);

        /// <summary>Hạn phản hồi khi đã biết bước đang chờ (trang chi tiết hồ sơ đã tự tính bước này).</summary>
        Task<StepDeadline?> GetDeadlineAsync(int projectId, int pendingStep, DateTime now);
    }

    /// <summary>
    /// Hạn phản hồi (SLA) từng bước giao dịch.
    /// Bước đang chờ = bước hiển thị đầu tiên chưa có dữ liệu (cùng quy tắc trang chi tiết hồ sơ,
    /// ProjectController.GetProjectStepStatuses / BuildStepNavigation); bước NDA không áp dụng thì bỏ qua.
    /// Hạn = lần chuyển bước gần nhất + số giờ của bước đó.
    /// </summary>
    public class WorkflowSlaService : IWorkflowSlaService
    {
        private readonly AppDbContext _db;
        private readonly ISystemParameterService _params;
        private readonly WorkflowOptions _workflow;

        public WorkflowSlaService(AppDbContext db, ISystemParameterService @params, IOptions<WorkflowOptions> workflow)
        {
            _db = db;
            _params = @params;
            _workflow = workflow.Value;
        }

        public async Task<Dictionary<int, int>> GetSlaHoursAsync()
        {
            var result = new Dictionary<int, int>();
            if (!await _params.GetBoolAsync(ParameterKeys.WorkflowSlaEnabled, false)) return result;
            var raw = await _params.GetAsync(ParameterKeys.WorkflowSlaHours);
            if (string.IsNullOrWhiteSpace(raw)) return result;

            foreach (var part in raw.Split(new[] { ';', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var kv = part.Split(':', StringSplitOptions.TrimEntries);
                if (kv.Length == 2 && int.TryParse(kv[0], out var step) && int.TryParse(kv[1], out var hours)
                    && step >= 1 && step <= WorkflowOptions.TotalSteps && hours > 0)
                    result[step] = hours;
            }
            return result;
        }

        public async Task<StepDeadline?> GetDeadlineAsync(int projectId, int pendingStep, DateTime now)
        {
            var sla = await GetSlaHoursAsync();
            if (!sla.TryGetValue(pendingStep, out var hours)) return null;

            var starts = await GetStartTimesAsync(new[] { projectId }, new Dictionary<int, int> { [projectId] = pendingStep });
            return starts.TryGetValue(projectId, out var start) ? Build(projectId, pendingStep, hours, start, now) : null;
        }

        public async Task<Dictionary<int, StepDeadline>> GetDeadlinesAsync(IReadOnlyCollection<int> projectIds, DateTime now)
        {
            var result = new Dictionary<int, StepDeadline>();
            if (projectIds.Count == 0) return result;

            var sla = await GetSlaHoursAsync();
            if (sla.Count == 0) return result;

            var pending = await GetPendingStepsAsync(projectIds);
            var withSla = pending.Where(p => sla.ContainsKey(p.Value)).ToDictionary(p => p.Key, p => p.Value);
            if (withSla.Count == 0) return result;

            var starts = await GetStartTimesAsync(withSla.Keys.ToList(), withSla);
            foreach (var (projectId, step) in withSla)
                if (starts.TryGetValue(projectId, out var start))
                    result[projectId] = Build(projectId, step, sla[step], start, now);
            return result;
        }

        private static StepDeadline Build(int projectId, int step, int hours, DateTime start, DateTime now)
        {
            var due = start.AddHours(hours);
            return new StepDeadline
            {
                ProjectId = projectId,
                StepNumber = step,
                SlaHours = hours,
                StartedAt = start,
                DueAt = due,
                IsOverdue = now > due
            };
        }

        /// <summary>Bước đang chờ của từng hồ sơ; hồ sơ đã xong mọi bước hiển thị thì không có trong kết quả.</summary>
        private async Task<Dictionary<int, int>> GetPendingStepsAsync(IReadOnlyCollection<int> ids)
        {
            var ndaIds = ids.Select(i => (int?)i).ToList();

            var tech = await _db.TechTransferRequests.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId))
                .Select(x => new { x.ProjectId, x.Id, x.StatusId, x.FromId, x.TypeData }).ToListAsync();
            var techFirst = tech.Where(x => x.ProjectId.HasValue).GroupBy(x => x.ProjectId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Id).First());

            var nda = (await _db.NDAAgreements.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId))
                    .Select(x => new { x.ProjectId, x.Id, x.DaDongY }).ToListAsync())
                .Where(x => x.ProjectId.HasValue).GroupBy(x => x.ProjectId!.Value)
                .ToDictionary(g => g.Key, g => g.OrderBy(x => x.Id).First().DaDongY ? 2 : 0);

            var rfq = await Status(_db.RFQRequests.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var sellerSelected = (await _db.Projects.AsNoTracking().Where(x => ids.Contains(x.Id) && x.SelectedSellerId != null)
                .Select(x => x.Id).ToListAsync()).ToHashSet();
            var negotiation = await Status(_db.NegotiationForms.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var legal = await Status(_db.LegalReviewForms.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var payment = await Status(_db.AdvancePaymentConfirmations.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var pilot = await Status(_db.PilotTestReports.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var handover = await Status(_db.HandoverReports.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var training = await Status(_db.TrainingHandovers.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var techDoc = await Status(_db.TechnicalDocHandovers.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var acceptance = await Status(_db.AcceptanceReports.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));
            var liquidation = await Status(_db.LiquidationReports.AsNoTracking().Where(x => ndaIds.Contains(x.ProjectId)).Select(x => new StatusRow { ProjectId = x.ProjectId, Id = x.Id, StatusId = x.StatusId }));

            // Bước 6, 7 lấy theo hợp đồng còn hiệu lực, phiên bản mới nhất
            var contract = (await _db.ProjectContracts.AsNoTracking().Where(x => ids.Contains(x.ProjectId) && x.IsActive)
                    .Select(x => new { x.ProjectId, x.VersionNumber, x.StatusId }).ToListAsync())
                .GroupBy(x => x.ProjectId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.VersionNumber).First().StatusId);

            // Bước 2 (NDA) chỉ áp dụng khi sản phẩm CNTB nguồn yêu cầu bảo mật
            var productIds = techFirst.Values.Where(t => t.FromId.HasValue && (t.TypeData ?? 1) == 1).Select(t => t.FromId!.Value).Distinct().ToList();
            var ndaProducts = (await _db.SanPhamCNTBs.AsNoTracking()
                    .Where(p => productIds.Contains(p.ID) && p.RequiresNDA == true).Select(p => p.ID).ToListAsync()).ToHashSet();

            var result = new Dictionary<int, int>();
            var visible = _workflow.EffectiveVisibleStepCount;
            foreach (var id in ids)
            {
                techFirst.TryGetValue(id, out var t);
                var requiresNda = t?.FromId != null && (t.TypeData ?? 1) == 1 && ndaProducts.Contains(t.FromId.Value);
                int G(Dictionary<int, int> d) => d.TryGetValue(id, out var v) ? v : 0;
                var contractStatus = contract.TryGetValue(id, out var cs) ? cs : (int?)null;
                var done = ProjectStepStatusReader.Evaluate(sellerSelected.Contains(id), G(negotiation), contractStatus, G(legal));

                var statuses = new[]
                {
                    t?.StatusId ?? 0,                       // 1 Yêu cầu chuyển giao
                    requiresNda ? G(nda) : 2,               // 2 NDA (không áp dụng = đã xử lý)
                    G(rfq), done.Proposal, done.Negotiation, // 3, 4, 5
                    done.LegalReview,                       // 6 Kiểm tra pháp lý
                    done.Signing,                           // 7 Ký hợp đồng
                    G(payment), G(pilot), G(handover), G(training), G(techDoc), G(acceptance), G(liquidation) // 8–14
                };

                for (var i = 0; i < visible; i++)
                {
                    if (statuses[i] == 0) { result[id] = i + 1; break; }
                }
            }
            return result;

            // Bản ghi đầu tiên (Id nhỏ nhất) của mỗi hồ sơ, như FirstOrDefaultAsync ở trang chi tiết
            static async Task<Dictionary<int, int>> Status(IQueryable<StatusRow> q)
                => (await q.ToListAsync())
                    .Where(r => r.ProjectId.HasValue)
                    .GroupBy(r => r.ProjectId!.Value)
                    .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Id).First().StatusId);
        }

        private class StatusRow
        {
            public int? ProjectId { get; set; }
            public int Id { get; set; }
            public int StatusId { get; set; }
        }

        /// <summary>
        /// Mốc bắt đầu tính hạn của bước đang chờ: lần chuyển bước gần nhất trước bước đó
        /// (ngày hoàn thành bước ở ProjectSteps hoặc nhật ký chuyển bước), không có thì lấy ngày tạo hồ sơ.
        /// </summary>
        private async Task<Dictionary<int, DateTime>> GetStartTimesAsync(IReadOnlyCollection<int> ids, Dictionary<int, int> pendingStep)
        {
            var created = await _db.Projects.AsNoTracking().Where(p => ids.Contains(p.Id))
                .Select(p => new { p.Id, p.CreatedDate }).ToDictionaryAsync(p => p.Id, p => p.CreatedDate);

            var completed = await _db.ProjectSteps.AsNoTracking()
                .Where(s => ids.Contains(s.ProjectId) && s.CompletedDate != null)
                .Select(s => new { s.ProjectId, s.StepNumber, s.CompletedDate }).ToListAsync();

            var transitions = await _db.WorkflowTransitionLogs.AsNoTracking()
                .Where(l => ids.Contains(l.ProjectId))
                .Select(l => new { l.ProjectId, l.ToStep, l.CreatedAt }).ToListAsync();

            var result = new Dictionary<int, DateTime>();
            foreach (var id in ids)
            {
                if (!created.TryGetValue(id, out var start)) continue;
                var step = pendingStep[id];

                foreach (var c in completed.Where(c => c.ProjectId == id && c.StepNumber < step))
                    if (c.CompletedDate!.Value > start) start = c.CompletedDate.Value;

                // Nhật ký lưu giờ UTC; ProjectSteps và Projects lưu giờ máy chủ
                foreach (var l in transitions.Where(l => l.ProjectId == id && l.ToStep <= step))
                {
                    var local = DateTime.SpecifyKind(l.CreatedAt, DateTimeKind.Utc).ToLocalTime();
                    if (local > start) start = local;
                }
                result[id] = start;
            }
            return result;
        }
    }
}
