using TechExchangeApp.Entities;

namespace TechExchangeApp.Interfaces
{
    public interface IContractApprovalService
    {
        /// <summary>Add or update approval decision for the given role on the active contract.</summary>
        Task<(bool ok, string message)> SubmitDecisionAsync(
            int contractId, int userId, int role, bool approved, string? comment,
            string? ipAddress, string? userAgent);

        /// <summary>Get all approval records for a contract version.</summary>
        Task<List<ContractApproval>> GetApprovalSummaryAsync(int contractId);

        /// <summary>Các bên phải duyệt hợp đồng: Buyer(1) + Seller(2); thêm Consultant(3) khi hồ sơ có tư vấn viên.</summary>
        Task<List<int>> GetRequiredRolesAsync(int projectId);

        /// <summary>Returns true only when every required role (see GetRequiredRolesAsync) has Approved.</summary>
        Task<bool> AllPartiesApprovedAsync(int contractId);
    }
}
