using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Enums;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Trạng thái các bước giao dịch của một hồ sơ, đọc từ dữ liệu thật của từng bước.
    /// Dùng chung cho trang chi tiết hồ sơ và trang Tổng quan để hai nơi tính số bước giống nhau.
    /// </summary>
    public static class ProjectStepStatusReader
    {
        public static async Task<Dictionary<string, int>> GetStatusesAsync(AppDbContext context, int projectId)
        {
            var statuses = new Dictionary<string, int>();

            var tech = await context.TechTransferRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["TechTransfer"] = tech?.StatusId ?? 0;

            var nda = await context.NDAAgreements.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            // NDA is completed when user has agreed to terms
            statuses["NDA"] = (nda != null && nda.DaDongY) ? 2 : 0;

            var rfq = await context.RFQRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["RFQ"] = rfq?.StatusId ?? 0;

            var negotiation = await context.NegotiationForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);

            var legalReview = await context.LegalReviewForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            // Step 6 uses ProjectContracts, not LegalReviewForms – derive status from contract
            var contractForStatus = await context.ProjectContracts
                .Where(x => x.ProjectId == projectId && x.IsActive)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefaultAsync();
            var sellerSelected = await context.Projects.AnyAsync(x => x.Id == projectId && x.SelectedSellerId != null);

            var done = Evaluate(sellerSelected, negotiation?.StatusId ?? 0, contractForStatus?.StatusId, legalReview?.StatusId ?? 0);
            statuses["Proposal"] = done.Proposal;
            statuses["Negotiation"] = done.Negotiation;
            statuses["LegalReview"] = done.LegalReview;
            statuses["Signing"] = done.Signing;
            // Không phải bước: bước Thương lượng đã mở (có biên bản), dùng để mở phần soạn hợp đồng
            statuses["NegotiationStarted"] = negotiation?.StatusId ?? 0;

            var payment = await context.AdvancePaymentConfirmations.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["AdvancePayment"] = payment?.StatusId ?? 0;

            var pilotTest = await context.PilotTestReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["PilotTest"] = pilotTest?.StatusId ?? 0;

            var handover = await context.HandoverReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Handover"] = handover?.StatusId ?? 0;

            var training = await context.TrainingHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Training"] = training?.StatusId ?? 0;

            var techDoc = await context.TechnicalDocHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["TechDoc"] = techDoc?.StatusId ?? 0;

            var acceptance = await context.AcceptanceReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Acceptance"] = acceptance?.StatusId ?? 0;

            var liquidation = await context.LiquidationReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Liquidation"] = liquidation?.StatusId ?? 0;

            return statuses;
        }

        /// <summary>
        /// Trạng thái hoàn thành của bước 4–7 (0 = chưa xong). Có dữ liệu nháp không tính là xong:
        /// báo giá phải được bên mua chọn, biên bản thương lượng đủ hai bên ký, hợp đồng đã chốt, hợp đồng đủ hai chữ ký.
        /// </summary>
        public static (int Proposal, int Negotiation, int LegalReview, int Signing) Evaluate(
            bool sellerSelected, int negotiation, int? contract, int legalReview)
        {
            var active = contract is null or (int)ContractStatus.Archived ? 0 : contract.Value;
            var finalized = active >= (int)ContractStatus.ReadyToSign;
            return (
                sellerSelected ? (int)ProposalStatus.Selected : 0,
                // Hợp đồng đã chốt thì thương lượng coi như xong
                negotiation == (int)NegotiationStatus.Completed || finalized ? (int)NegotiationStatus.Completed : 0,
                contract.HasValue ? (finalized ? active : 0) : legalReview,
                active >= (int)ContractStatus.FullySigned ? active : 0);
        }

        /// <summary>Bước 2 (NDA) có áp dụng cho hồ sơ không, suy từ cấu hình bảo mật ban đầu của sản phẩm CNTB nguồn.</summary>
        public static async Task<bool> GetRequiresNdaAsync(AppDbContext context, int projectId)
        {
            var tech = await context.TechTransferRequests.AsNoTracking()
                .Where(x => x.ProjectId == projectId)
                .Select(x => new { x.FromId, x.TypeData })
                .FirstOrDefaultAsync();

            // Chỉ suy cờ NDA từ sản phẩm CNTB (TypeData == 1). Mặc định khi chưa cấu hình: các bên chưa yêu cầu NDA.
            if (tech?.FromId == null || (tech.TypeData ?? 1) != 1) return false;

            var requires = await context.SanPhamCNTBs.AsNoTracking()
                .Where(p => p.ID == tech.FromId.Value)
                .Select(p => p.RequiresNDA)
                .FirstOrDefaultAsync();

            return requires == true;
        }

        public record Progress(List<int> VisibleSteps, Func<int, bool> IsCompleted, int CompletedCount, int CurrentStep, int Percent);

        /// <summary>
        /// Tiến độ hồ sơ như thanh tiến trình trong trang chi tiết (_ProjectStepsNav), dùng cho Tổng quan và danh sách hồ sơ:
        /// bỏ ô NDA khi hồ sơ không cần NDA, bước 5 và 6 gộp một ô, đếm theo số ô đang hiển thị.
        /// </summary>
        public static async Task<Progress> GetProgressAsync(AppDbContext context, Configuration.WorkflowOptions options, int projectId)
        {
            const int merged = 5, legalReview = 6;
            var statuses = await GetStatusesAsync(context, projectId);
            var requiresNda = await GetRequiresNdaAsync(context, projectId);
            bool Done(int n) => statuses[StepKeys[n - 1]] > 0;
            bool IsCompleted(int n) => Done(n) && (n != merged || !options.IsStepVisible(legalReview) || Done(legalReview));

            var visible = Enumerable.Range(1, StepKeys.Length)
                .Where(n => options.IsStepVisible(n) && n != legalReview && !(n == 2 && !requiresNda))
                .ToList();
            var completed = visible.Count(IsCompleted);
            var current = visible.FirstOrDefault(n => !IsCompleted(n));
            if (current == 0) current = visible.LastOrDefault(1);
            return new Progress(visible, IsCompleted, completed, current,
                visible.Count > 0 ? (int)Math.Round(completed / (double)visible.Count * 100) : 0);
        }

        /// <summary>Trạng thái theo số bước 1..14, cùng thứ tự với thanh tiến trình của hồ sơ.</summary>
        public static readonly string[] StepKeys =
        {
            "TechTransfer", "NDA", "RFQ", "Proposal", "Negotiation", "LegalReview", "Signing",
            "AdvancePayment", "PilotTest", "Handover", "Training", "TechDoc", "Acceptance", "Liquidation"
        };
    }
}
