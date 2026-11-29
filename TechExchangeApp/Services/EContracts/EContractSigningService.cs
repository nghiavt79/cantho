using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services.EContracts
{
    /// <summary>Thông tin Bước 7 cho hợp đồng ký qua eContract MobiFone.</summary>
    public class EContractSigningView
    {
        public int IntegrationState { get; set; }
        public int? EContractStatus { get; set; }
        public long? EContractId { get; set; }
        public string? EContractNo { get; set; }
        public DateTime? IssuedAt { get; set; }
        public DateTime? SyncedAt { get; set; }
        public DateTime? CompletedAt { get; set; }
        public bool HasFrozenPdf { get; set; }
        public bool HasSignedPdf { get; set; }
        public string? LastError { get; set; }
        public List<EContractRecipient> Recipients { get; set; } = new();
    }

    public interface IEContractSigningService
    {
        /// <summary>Tham số ECONTRACT_ENABLED = 1 thì hợp đồng mới chốt ký chuyển sang eContract.</summary>
        Task<bool> IsEnabledAsync();

        /// <summary>
        /// Gọi khi chốt "Sẵn sàng ký" (chưa SaveChanges). Tắt tham số: không làm gì, giữ luồng ký cũ (LocalSigner/OTP).
        /// Bật: khóa PDF bất biến và chốt SigningProvider = ECONTRACT cho hợp đồng này.
        /// </summary>
        Task<(bool ok, string message)> PrepareOnReadyToSignAsync(ProjectContract contract);

        /// <summary>Tạo hợp đồng trên eContract rồi phát hành. Lần sau chỉ làm tiếp phần còn dở.</summary>
        Task<(bool ok, string message)> PublishAsync(int contractId, int userId);

        /// <summary>Đọc trạng thái trên eContract; khi đã ký xong thì tải PDF cuối và hoàn thành Bước 7.</summary>
        Task<(bool ok, string message)> SyncAsync(int contractId, int? userId = null, CancellationToken cancellationToken = default);

        Task<EContractSigningView> GetViewAsync(int contractId);
    }

    public static class EContractSigning
    {
        public static bool IsEContract(ProjectContract? contract)
            => contract != null && string.Equals(contract.SigningProvider, EContractConstants.ProviderName, StringComparison.OrdinalIgnoreCase);

        public const string BlockedMessage = "Hợp đồng này ký trên eContract MobiFone, không ký trực tiếp trên Sàn.";
    }

    public class EContractSigningService : IEContractSigningService
    {
        // Loại bên tham gia theo mẫu Postman: 1 = tổ chức của tài khoản tạo, 3 = đối tác cá nhân.
        // 2 = đối tác tổ chức: CHƯA kiểm chứng với MobiFone (Giai đoạn 0).
        private const int ParticipantOrganization = 2;
        private const int ParticipantIndividual = 3;
        private const int SearchPageSize = 50;
        private const int SearchMaxPages = 20;
        private static readonly SemaphoreSlim CompleteLock = new(1, 1);
        private static readonly Regex CardIdPattern = new(@"^[0-9A-Za-z\-]{9,20}$", RegexOptions.Compiled);

        private readonly AppDbContext _context;
        private readonly IEContractClient _client;
        private readonly ISignaturePlacementService _placement;
        private readonly ISystemParameterService _parameters;
        private readonly IHashService _hash;
        private readonly IContractAuditService _audit;
        private readonly IWorkflowService _workflow;
        private readonly INotificationQueueService _notify;
        private readonly HtmlToPdfService _htmlToPdf;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<EContractSigningService> _logger;

        public EContractSigningService(
            AppDbContext context, IEContractClient client, ISignaturePlacementService placement,
            ISystemParameterService parameters, IHashService hash, IContractAuditService audit,
            IWorkflowService workflow, INotificationQueueService notify, HtmlToPdfService htmlToPdf,
            IWebHostEnvironment env, ILogger<EContractSigningService> logger)
        {
            _context = context;
            _client = client;
            _placement = placement;
            _parameters = parameters;
            _hash = hash;
            _audit = audit;
            _workflow = workflow;
            _notify = notify;
            _htmlToPdf = htmlToPdf;
            _env = env;
            _logger = logger;
        }

        public Task<bool> IsEnabledAsync() => _parameters.GetBoolAsync(ParameterKeys.EContractEnabled, false);

        // ── Chốt provider + khóa PDF ─────────────────────────────────────────

        public async Task<(bool ok, string message)> PrepareOnReadyToSignAsync(ProjectContract contract)
        {
            if (!string.IsNullOrEmpty(contract.SigningProvider)) return (true, "");
            if (!await IsEnabledAsync()) return (true, ""); // giữ luồng ký cũ

            byte[] pdf;
            var orig = contract.OriginalFilePath;
            bool uploadedPdf = !string.IsNullOrEmpty(orig) && File.Exists(orig)
                && orig.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                && !orig.EndsWith("_generated.pdf", StringComparison.OrdinalIgnoreCase);

            if (contract.SourceType == 2 && uploadedPdf)
            {
                pdf = await File.ReadAllBytesAsync(orig!);
            }
            else if (!string.IsNullOrEmpty(contract.HtmlContent))
            {
                var html = Regex.Replace(contract.HtmlContent, @"<div class=""watermark"">[\s\S]*?</div>", "");
                pdf = _htmlToPdf.Convert(html, contract.Title);
            }
            else
            {
                return (false, "Ký qua eContract cần hợp đồng dạng PDF. Vui lòng tải lên bản PDF (chưa hỗ trợ DOCX).");
            }

            var dir = ProjectDir(contract.ProjectId);
            var path = Path.Combine(dir, $"contract_{contract.Id}_v{contract.VersionNumber}_frozen_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf");
            await File.WriteAllBytesAsync(path, pdf);

            contract.SigningProvider = EContractConstants.ProviderName;
            contract.EContractEnv = (await _parameters.GetAsync(ParameterKeys.EContractEnv))?.Trim() is { Length: > 0 } env ? env : "PROD";
            contract.FrozenPdfPath = path;
            contract.FrozenPdfSha256 = _hash.ComputeSha256(pdf);
            contract.IntegrationState = (int)EContractIntegrationState.None;
            return (true, "");
        }

        // ── Tạo + phát hành ──────────────────────────────────────────────────

        public async Task<(bool ok, string message)> PublishAsync(int contractId, int userId)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            if (contract == null) return (false, "Không tìm thấy hợp đồng.");
            if (!EContractSigning.IsEContract(contract)) return (false, "Hợp đồng này không ký qua eContract.");
            if (contract.StatusId < (int)ContractStatus.ReadyToSign) return (false, "Hợp đồng chưa chốt sẵn sàng ký.");

            var state = (EContractIntegrationState)contract.IntegrationState;
            switch (state)
            {
                case EContractIntegrationState.Creating:
                case EContractIntegrationState.Issuing:
                    return (false, "Hợp đồng đang được gửi sang eContract, vui lòng đợi rồi bấm Kiểm tra trạng thái.");
                case EContractIntegrationState.Unknown:
                    return (false, "Lần gửi trước chưa rõ kết quả. Bấm Kiểm tra trạng thái để đối soát; nếu vẫn chưa rõ, liên hệ quản trị Sàn. Không gửi lại để tránh tạo trùng.");
                case EContractIntegrationState.Processing:
                case EContractIntegrationState.Completed:
                    return (false, "Hợp đồng đã phát hành trên eContract.");
            }

            if (contract.EContractId == null)
            {
                var created = await CreateAsync(contract, userId);
                if (!created.ok) return created;
            }

            return await IssueAsync(contract, userId);
        }

        private async Task<(bool ok, string message)> CreateAsync(ProjectContract contract, int userId)
        {
            if (string.IsNullOrEmpty(contract.FrozenPdfPath) || !File.Exists(contract.FrozenPdfPath))
                return (false, "Không tìm thấy bản PDF đã khóa của hợp đồng. Liên hệ quản trị Sàn.");

            var pdf = await File.ReadAllBytesAsync(contract.FrozenPdfPath);
            if (_hash.ComputeSha256(pdf) != contract.FrozenPdfSha256)
                return (false, "Bản PDF đã khóa bị thay đổi so với lúc chốt. Liên hệ quản trị Sàn.");

            var project = await _context.Projects.FindAsync(contract.ProjectId);
            if (project?.CreatedBy == null || project.SelectedSellerId == null)
                return (false, "Dự án chưa xác định đủ Bên mua và Bên bán.");

            var buyer = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == project.CreatedBy.Value);
            var seller = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == project.SelectedSellerId.Value);
            if (buyer == null || seller == null) return (false, "Không tìm thấy tài khoản Bên mua hoặc Bên bán.");

            // MST/CCCD lấy từ Hồ sơ tài khoản; trống thì lấy MST trong hồ sơ Nhà cung ứng của tài khoản đó
            var benACardId = await GetCardIdAsync(seller);
            var benBCardId = await GetCardIdAsync(buyer);

            // Bên A = Bán (bên chuyển giao), Bên B = Mua (bên nhận chuyển giao)
            var errors = new List<string>();
            var benA = BuildSigner(seller, 2, benACardId, "Bên A (Bên bán)", errors);
            var benB = BuildSigner(buyer, 1, benBCardId, "Bên B (Bên mua)", errors);
            if (errors.Count > 0) return (false, "Cần bổ sung trước khi gửi eContract: " + string.Join("; ", errors) + ".");
            if (string.Equals(benA.Email, benB.Email, StringComparison.OrdinalIgnoreCase))
                return (false, "Email người ký Bên A và Bên B trùng nhau.");

            var placeA = _placement.FindPlacement(pdf, EContractSignatureParty.BenA);
            var placeB = _placement.FindPlacement(pdf, EContractSignatureParty.BenB);
            if (placeA == null || placeB == null)
                return (false, "Không xác định được vị trí ký \"Đại diện Bên A/B\" trên PDF. Vui lòng dùng mẫu hợp đồng của Sàn hoặc liên hệ quản trị Sàn.");

            var typeId = await _parameters.GetIntAsync(ParameterKeys.EContractTypeId, 0);
            contract.EContractNo ??= $"MKX-{contract.ProjectId}-{contract.Id}-V{contract.VersionNumber}";

            var request = new EContractCreateRequest
            {
                Contract = new EContractInfo
                {
                    Name = Truncate(contract.Title ?? $"Hợp đồng dự án {contract.ProjectId}", 250),
                    Notes = $"Sàn giao dịch công nghệ – dự án #{contract.ProjectId}",
                    ContractNo = contract.EContractNo,
                    SignTime = DateTime.UtcNow,
                    ContractExpireTime = DateTime.UtcNow.AddDays(30),
                    TypeId = typeId > 0 ? typeId : null,
                    IsTemplate = false
                },
                Participants =
                {
                    Participant(benA, seller, 1),
                    Participant(benB, buyer, 2)
                },
                Fields =
                {
                    Field("Chữ ký Bên A", benA.Email!, placeA),
                    Field("Chữ ký Bên B", benB.Email!, placeB)
                }
            };

            var operation = await BeginOperationAsync(contract, "create", contract.FrozenPdfSha256);
            if (operation == null) return (false, "Hợp đồng đang được gửi sang eContract, vui lòng đợi.");

            contract.IntegrationState = (int)EContractIntegrationState.Creating;
            await _context.SaveChangesAsync();

            try
            {
                var created = await _client.CreateContractAsync(request, pdf, $"{contract.EContractNo}.pdf");

                contract.EContractId = created.Id;
                contract.EContractStatus = created.Status;
                contract.IntegrationState = (int)EContractIntegrationState.Created;
                contract.ModifiedBy = userId;
                contract.ModifiedDate = DateTime.UtcNow;
                operation.State = (int)EContractOperationState.Succeeded;
                operation.ModifiedDate = DateTime.UtcNow;

                SaveRecipient(contract.Id, benA, placeA);
                SaveRecipient(contract.Id, benB, placeB);
                await _context.SaveChangesAsync();

                await _audit.AppendAsync("ProjectContract", contract.Id.ToString(), "EContractCreated",
                    new { eContractId = created.Id, contract.EContractNo }, userId);
                return (true, "");
            }
            catch (EContractException ex)
            {
                await FailOperationAsync(contract, operation, ex);
                return (false, FailureMessage("Tạo hợp đồng trên eContract", ex));
            }
        }

        private async Task<(bool ok, string message)> IssueAsync(ProjectContract contract, int userId)
        {
            var operation = await BeginOperationAsync(contract, "issue", contract.EContractId?.ToString());
            if (operation == null) return (false, "Hợp đồng đang được phát hành, vui lòng đợi.");

            contract.IntegrationState = (int)EContractIntegrationState.Issuing;
            await _context.SaveChangesAsync();

            try
            {
                await _client.IssueContractAsync(contract.EContractId!.Value);

                contract.IntegrationState = (int)EContractIntegrationState.Processing;
                contract.EContractIssuedAt = DateTime.UtcNow;
                contract.StatusId = (int)ContractStatus.SigningInProgress;
                contract.ModifiedBy = userId;
                contract.ModifiedDate = DateTime.UtcNow;
                operation.State = (int)EContractOperationState.Succeeded;
                operation.ModifiedDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();

                await _audit.AppendAsync("ProjectContract", contract.Id.ToString(), "EContractIssued",
                    new { contract.EContractId }, userId);
                await NotifyPartiesAsync(contract.ProjectId, "✍️ Bước 7: Ký hợp đồng trên eContract",
                    "Hợp đồng đã được phát hành trên eContract MobiFone. Vui lòng kiểm tra email để nhận mật khẩu tạm, đăng nhập eContract và ký bằng USB Token.");

                // Đọc lại trạng thái; lỗi đọc không ảnh hưởng kết quả phát hành
                try { await SyncAsync(contract.Id, userId); } catch (Exception ex) { _logger.LogWarning(ex, "eContract sync after issue failed: {Id}", contract.Id); }

                return (true, "✅ Đã phát hành hợp đồng trên eContract. Hai bên kiểm tra email để đăng nhập eContract và ký.");
            }
            catch (EContractException ex)
            {
                // Bị từ chối rõ ràng: giữ EContractId, lần sau chỉ phát hành lại
                if (ex.Kind != EContractFailureKind.Unknown)
                {
                    operation.State = (int)EContractOperationState.Failed;
                    operation.Error = Truncate(ex.Message, 1000);
                    operation.ModifiedDate = DateTime.UtcNow;
                    contract.IntegrationState = (int)EContractIntegrationState.Created;
                    await _context.SaveChangesAsync();
                }
                else
                {
                    await FailOperationAsync(contract, operation, ex);
                }
                return (false, FailureMessage("Phát hành hợp đồng trên eContract", ex));
            }
        }

        // ── Đồng bộ ──────────────────────────────────────────────────────────

        public async Task<(bool ok, string message)> SyncAsync(int contractId, int? userId = null, CancellationToken cancellationToken = default)
        {
            var contract = await _context.ProjectContracts.FindAsync(new object[] { contractId }, cancellationToken);
            if (contract == null) return (false, "Không tìm thấy hợp đồng.");
            if (!EContractSigning.IsEContract(contract)) return (false, "Hợp đồng này không ký qua eContract.");

            if (contract.IntegrationState == (int)EContractIntegrationState.Completed)
                return (true, "Hợp đồng đã ký xong trên eContract.");
            if (contract.EContractId == null && contract.IntegrationState != (int)EContractIntegrationState.Unknown)
                return (false, "Hợp đồng chưa được gửi sang eContract.");

            var recipients = await _context.EContractRecipients.AsNoTracking()
                .Where(r => r.ProjectContractId == contractId).ToListAsync(cancellationToken);
            var email = recipients.FirstOrDefault(r => r.BusinessRole == 1)?.Email
                        ?? recipients.FirstOrDefault()?.Email
                        ?? await BuyerEmailAsync(contract.ProjectId);

            EContractDto? found;
            try
            {
                found = await FindOnEContractAsync(contract, email, cancellationToken);
            }
            catch (EContractException ex)
            {
                return (false, FailureMessage("Kiểm tra trạng thái trên eContract", ex));
            }

            contract.EContractSyncedAt = DateTime.UtcNow;
            if (found == null)
            {
                await _context.SaveChangesAsync(cancellationToken);
                return (false, "Chưa tìm thấy hợp đồng trên eContract. Vui lòng thử lại sau hoặc liên hệ quản trị Sàn.");
            }

            contract.EContractStatus = found.Status;

            // Đối soát lần gửi chưa rõ kết quả
            if (contract.IntegrationState == (int)EContractIntegrationState.Unknown)
            {
                contract.EContractId ??= found.Id;
                contract.IntegrationState = found.Status >= EContractConstants.ContractProcessing
                    ? (int)EContractIntegrationState.Processing
                    : (int)EContractIntegrationState.Created;
                if (found.Status >= EContractConstants.ContractProcessing && contract.EContractIssuedAt == null)
                    contract.EContractIssuedAt = DateTime.UtcNow;
                await ResolveUnknownOperationsAsync(contract.Id);
            }

            await _context.SaveChangesAsync(cancellationToken);

            switch (found.Status)
            {
                case EContractConstants.ContractSigned:
                    return await CompleteAsync(contract, userId, cancellationToken);
                case EContractConstants.ContractRejected:
                case EContractConstants.ContractCancelled:
                    contract.IntegrationState = (int)EContractIntegrationState.Failed;
                    await _context.SaveChangesAsync(cancellationToken);
                    return (false, found.Status == EContractConstants.ContractRejected
                        ? "Hợp đồng đã bị từ chối ký trên eContract."
                        : "Hợp đồng đã bị hủy trên eContract.");
                default:
                    return (true, found.Status >= EContractConstants.ContractProcessing
                        ? "Hợp đồng đang chờ các bên ký trên eContract."
                        : "Hợp đồng đã tạo trên eContract, chưa phát hành.");
            }
        }

        private async Task<EContractDto?> FindOnEContractAsync(ProjectContract contract, string? email, CancellationToken cancellationToken)
        {
            for (var page = 0; page < SearchMaxPages; page++)
            {
                var result = await _client.SearchContractsAsync(email, null, page, SearchPageSize, cancellationToken);
                var match = result.Entities.FirstOrDefault(e =>
                    contract.EContractId != null
                        ? e.Id == contract.EContractId
                        : !string.IsNullOrEmpty(contract.EContractNo) && e.ContractNo == contract.EContractNo);
                if (match != null) return match;
                if (result.Entities.Count == 0 || page + 1 >= result.TotalPages) break;
            }
            return null;
        }

        private async Task<(bool ok, string message)> CompleteAsync(ProjectContract contract, int? userId, CancellationToken cancellationToken)
        {
            await CompleteLock.WaitAsync(cancellationToken);
            try
            {
                await _context.Entry(contract).ReloadAsync(cancellationToken);
                if (contract.IntegrationState == (int)EContractIntegrationState.Completed)
                    return (true, "Hợp đồng đã ký xong trên eContract.");

                byte[] signed;
                try
                {
                    var docs = await _client.GetDocumentsAsync(contract.EContractId!.Value, cancellationToken);
                    var final = docs.Where(d => d.Type == EContractConstants.DocumentTypeFinally && !string.IsNullOrEmpty(d.Path))
                                    .OrderByDescending(d => d.Id).FirstOrDefault();
                    if (final == null)
                        return (false, "Đã ký trên eContract, đang chờ eContract tạo bản PDF cuối.");
                    signed = await _client.DownloadPdfAsync(final.Path!, cancellationToken);
                }
                catch (EContractException ex)
                {
                    return (false, "Đã ký trên eContract, đang đồng bộ bản PDF đã ký. " + ex.Message);
                }

                var path = Path.Combine(ProjectDir(contract.ProjectId), $"contract_{contract.Id}_econtract_signed_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf");
                await File.WriteAllBytesAsync(path, signed, cancellationToken);
                var sha = _hash.ComputeSha256(signed);

                contract.SignedFilePath = path;
                contract.SignedFileName = Path.GetFileName(path);
                contract.Sha256Signed = sha;
                contract.StatusId = (int)ContractStatus.FullySigned;
                contract.IntegrationState = (int)EContractIntegrationState.Completed;
                contract.EContractCompletedAt = DateTime.UtcNow;
                contract.ModifiedDate = DateTime.UtcNow;

                var project = await _context.Projects.FindAsync(new object[] { contract.ProjectId }, cancellationToken);
                AddSignature(contract.Id, project?.CreatedBy, 1, ContractSignatureType.BuyerEContract, sha);
                AddSignature(contract.Id, project?.SelectedSellerId, 2, ContractSignatureType.SellerEContract, sha);
                await _context.SaveChangesAsync(cancellationToken);

                await _workflow.CompleteStep(contract.ProjectId, 7);
                await _audit.AppendAsync("Project", contract.ProjectId.ToString(), "Step7Completed",
                    new { contractId = contract.Id, provider = EContractConstants.ProviderName, contract.EContractId, sha256 = sha }, userId);
                await NotifyPartiesAsync(contract.ProjectId, "✅ Bước 7: Hợp đồng đã ký đầy đủ",
                    "Hai bên đã ký hợp đồng trên eContract MobiFone. Bản PDF đã ký đã được lưu trên Sàn.");

                _logger.LogInformation("eContract completed: contract {Id}, project {ProjectId}", contract.Id, contract.ProjectId);
                return (true, "✅ Hợp đồng đã ký đầy đủ trên eContract. Bước 7 đã hoàn thành.");
            }
            finally
            {
                CompleteLock.Release();
            }
        }

        public async Task<EContractSigningView> GetViewAsync(int contractId)
        {
            var c = await _context.ProjectContracts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == contractId);
            var view = new EContractSigningView();
            if (c == null) return view;

            view.IntegrationState = c.IntegrationState;
            view.EContractStatus = c.EContractStatus;
            view.EContractId = c.EContractId;
            view.EContractNo = c.EContractNo;
            view.IssuedAt = c.EContractIssuedAt;
            view.SyncedAt = c.EContractSyncedAt;
            view.CompletedAt = c.EContractCompletedAt;
            view.HasFrozenPdf = !string.IsNullOrEmpty(c.FrozenPdfPath) && File.Exists(c.FrozenPdfPath);
            view.HasSignedPdf = c.IntegrationState == (int)EContractIntegrationState.Completed
                                && !string.IsNullOrEmpty(c.SignedFilePath) && File.Exists(c.SignedFilePath);
            view.Recipients = await _context.EContractRecipients.AsNoTracking()
                .Where(r => r.ProjectContractId == contractId).OrderBy(r => r.Ordering).ThenByDescending(r => r.BusinessRole).ToListAsync();
            view.LastError = await _context.EContractOperations.AsNoTracking()
                .Where(o => o.ProjectContractId == contractId && o.State != (int)EContractOperationState.Succeeded)
                .OrderByDescending(o => o.Id).Select(o => o.Error).FirstOrDefaultAsync();
            return view;
        }

        // ── Hỗ trợ ───────────────────────────────────────────────────────────

        private string ProjectDir(int projectId)
        {
            // Ngoài wwwroot: chỉ tải qua endpoint có kiểm quyền
            var dir = Path.Combine(_env.ContentRootPath, "App_Data", "econtract", $"proj_{projectId}");
            Directory.CreateDirectory(dir);
            return dir;
        }

        private sealed record Signer(int UserId, int BusinessRole, string Name, string? Email, string? Phone, string? CardId, bool IsOrganization);

        private static Signer BuildSigner(ApplicationUser user, int role, string? cardId, string label, List<string> errors)
        {
            var name = (user.FullName ?? user.UserName ?? "").Trim();
            var email = user.Email?.Trim();
            var phone = (user.PhoneNumber ?? user.Phone)?.Trim();
            cardId = cardId?.Trim();

            if (string.IsNullOrEmpty(name)) errors.Add($"{label}: họ tên");
            if (string.IsNullOrEmpty(email) || !email.Contains('@')) errors.Add($"{label}: email");
            if (string.IsNullOrEmpty(cardId) || !CardIdPattern.IsMatch(cardId)) errors.Add($"{label}: chưa khai MST/CCCD trong Hồ sơ tài khoản");

            return new Signer(user.Id, role, name, email, string.IsNullOrEmpty(phone) ? null : phone, cardId, user.AccountTypeId == 2);
        }

        private static EContractParticipant Participant(Signer s, ApplicationUser user, int ordering) => new()
        {
            Name = Truncate(s.Name, 200),
            Type = s.IsOrganization ? ParticipantOrganization : ParticipantIndividual,
            Ordering = ordering,
            Recipients =
            {
                new EContractRecipientRequest
                {
                    Name = Truncate(s.Name, 200),
                    Email = s.Email,
                    Phone = s.Phone,
                    Role = EContractConstants.RoleSigner,
                    Ordering = 1,
                    SignType = { new EContractSignType { Id = EContractConstants.SignTypeUsbToken } },
                    CardId = s.CardId,
                    LoginBy = "email"
                }
            }
        };

        private static EContractFieldRequest Field(string name, string email, EContractSignaturePlacement p) => new()
        {
            Name = name,
            EmailOrPhone = email,
            Type = EContractConstants.FieldTypeDigitalSign,
            Page = p.Page,
            CoordinateX = p.X,
            CoordinateY = p.Y,
            Width = p.Width,
            Height = p.Height
        };

        private void SaveRecipient(int contractId, Signer s, EContractSignaturePlacement p)
        {
            // Snapshot người ký lúc phát hành
            var recipient = _context.EContractRecipients
                .FirstOrDefault(r => r.ProjectContractId == contractId && r.BusinessRole == s.BusinessRole);
            if (recipient == null)
            {
                recipient = new EContractRecipient { ProjectContractId = contractId, BusinessRole = s.BusinessRole };
                _context.EContractRecipients.Add(recipient);
            }
            recipient.UserId = s.UserId;
            recipient.FullName = Truncate(s.Name, 200);
            recipient.Email = s.Email;
            recipient.Phone = s.Phone;
            recipient.CardId = s.CardId;
            recipient.Ordering = s.BusinessRole == 2 ? 1 : 2;
            recipient.ModifiedDate = DateTime.UtcNow;
            _context.SaveChanges(); // cần Id cho vùng ký
            _context.EContractFields.Add(new EContractField
            {
                EContractRecipientId = recipient.Id,
                FieldType = EContractConstants.FieldTypeDigitalSign,
                Page = p.Page,
                CoordinateX = p.X,
                CoordinateY = p.Y,
                Width = p.Width,
                Height = p.Height
            });
        }

        private void AddSignature(int contractId, int? userId, int role, ContractSignatureType type, string sha)
        {
            if (userId == null) return;
            var request = new ContractSignatureRequest
            {
                ContractId = contractId,
                UserId = userId.Value,
                Role = role,
                SignatureType = (int)type,
                Provider = EContractConstants.ProviderName,
                StatusId = (int)ContractSignatureStatus.Completed,
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow
            };
            _context.ContractSignatureRequests.Add(request);
            _context.SaveChanges(); // cần Id cho SignatureRequestId
            _context.ContractSignatures.Add(new ContractSignature
            {
                ContractId = contractId,
                SignatureRequestId = request.Id,
                UserId = userId.Value,
                Role = role,
                SignatureType = (int)type,
                Provider = EContractConstants.ProviderName,
                SignedHash = sha,
                // Không có thời điểm ký từng bên và chứng thư từ API: không tự điền; chưa xác minh
                SignedAt = null,
                VerificationStatus = 0
            });
        }

        /// <summary>Ghi checkpoint trước khi gọi API ghi; trùng khóa nghĩa là đang có yêu cầu khác xử lý.</summary>
        private async Task<EContractOperation?> BeginOperationAsync(ProjectContract contract, string action, string? input)
        {
            var attempt = await _context.EContractOperations.CountAsync(o => o.ProjectContractId == contract.Id && o.Action == action) + 1;
            var operation = new EContractOperation
            {
                OperationKey = $"{action}:{contract.EContractEnv}:{contract.Id}:{attempt}",
                Action = action,
                ProjectContractId = contract.Id,
                InputSha256 = input,
                State = (int)EContractOperationState.Pending,
                CorrelationId = Guid.NewGuid().ToString("N"),
                LeaseUntil = DateTime.UtcNow.AddMinutes(5)
            };
            _context.EContractOperations.Add(operation);
            try
            {
                await _context.SaveChangesAsync();
                return operation;
            }
            catch (DbUpdateException)
            {
                _context.Entry(operation).State = EntityState.Detached;
                return null;
            }
        }

        private async Task FailOperationAsync(ProjectContract contract, EContractOperation operation, EContractException ex)
        {
            var unknown = ex.Kind == EContractFailureKind.Unknown;
            operation.State = unknown ? (int)EContractOperationState.Unknown : (int)EContractOperationState.Failed;
            operation.Error = Truncate(ex.Message, 1000);
            operation.ModifiedDate = DateTime.UtcNow;
            contract.IntegrationState = unknown ? (int)EContractIntegrationState.Unknown : (int)EContractIntegrationState.Failed;
            await _context.SaveChangesAsync();
            _logger.LogWarning("eContract {Action} failed for contract {Id}: {Kind}", operation.Action, contract.Id, ex.Kind);
        }

        private async Task ResolveUnknownOperationsAsync(int contractId)
        {
            var ops = await _context.EContractOperations
                .Where(o => o.ProjectContractId == contractId && o.State == (int)EContractOperationState.Unknown).ToListAsync();
            foreach (var op in ops)
            {
                op.State = (int)EContractOperationState.Succeeded;
                op.Error = Truncate("Đã đối soát: thấy hợp đồng trên eContract. " + op.Error, 1000);
                op.ModifiedDate = DateTime.UtcNow;
            }
        }

        private static string FailureMessage(string action, EContractException ex) => ex.Kind switch
        {
            EContractFailureKind.Unknown => $"{action}: chưa rõ kết quả ({ex.Message}). Bấm Kiểm tra trạng thái để đối soát, không gửi lại.",
            EContractFailureKind.Configuration or EContractFailureKind.Authentication => $"{action} thất bại: {ex.Message} Liên hệ quản trị Sàn.",
            _ => $"{action} bị từ chối: {ex.Message}"
        };

        private async Task<string?> GetCardIdAsync(ApplicationUser user)
        {
            if (!string.IsNullOrWhiteSpace(user.SoDinhDanh)) return user.SoDinhDanh.Trim();
            var mst = await _context.NhaCungUngs.AsNoTracking()
                .Where(n => n.UserId == user.Id && n.LanguageId == 1 && n.MaSoThue != null && n.MaSoThue != "")
                .OrderByDescending(n => n.CungUngId).Select(n => n.MaSoThue).FirstOrDefaultAsync();
            return mst?.Replace(" ", "").Trim();
        }

        private async Task<string?> BuyerEmailAsync(int projectId)
        {
            var buyerId = await _context.Projects.Where(p => p.Id == projectId).Select(p => p.CreatedBy).FirstOrDefaultAsync();
            return buyerId == null ? null
                : await _context.Users.Where(u => u.Id == buyerId).Select(u => u.Email).FirstOrDefaultAsync();
        }

        private async Task NotifyPartiesAsync(int projectId, string title, string message)
        {
            try
            {
                var p = await _context.Projects.AsNoTracking().FirstOrDefaultAsync(x => x.Id == projectId);
                if (p?.CreatedBy != null) await _notify.QueueAsync(p.CreatedBy.Value, projectId, title, message);
                if (p?.SelectedSellerId != null) await _notify.QueueAsync(p.SelectedSellerId.Value, projectId, title, message);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "eContract notify failed for project {Id}", projectId);
            }
        }

        private static string Truncate(string value, int max) => value.Length > max ? value[..max] : value;
    }
}
