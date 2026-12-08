using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;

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
            statuses["NDA"] = (nda != null && nda.DaDongY) ? 2 : (nda != null ? 1 : 0);

            var rfq = await context.RFQRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["RFQ"] = rfq?.StatusId ?? 0;

            var proposal = await context.ProposalSubmissions.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Proposal"] = proposal?.StatusId ?? 0;

            var negotiation = await context.NegotiationForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Negotiation"] = negotiation?.StatusId ?? 0;

            var legalReview = await context.LegalReviewForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            // Step 6 uses ProjectContracts, not LegalReviewForms – derive status from contract
            var contractForStatus = await context.ProjectContracts
                .Where(x => x.ProjectId == projectId && x.IsActive)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefaultAsync();
            statuses["LegalReview"] = contractForStatus != null ? contractForStatus.StatusId : (legalReview?.StatusId ?? 0);

            statuses["Signing"] = contractForStatus?.StatusId ?? 0;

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

        /// <summary>Trạng thái theo số bước 1..14, cùng thứ tự với thanh tiến trình của hồ sơ.</summary>
        public static readonly string[] StepKeys =
        {
            "TechTransfer", "NDA", "RFQ", "Proposal", "Negotiation", "LegalReview", "Signing",
            "AdvancePayment", "PilotTest", "Handover", "Training", "TechDoc", "Acceptance", "Liquidation"
        };
    }
}
