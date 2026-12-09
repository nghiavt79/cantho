using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    public class ContractSigningService : IContractSigningService
    {
        private readonly AppDbContext             _context;
        private readonly IESignGateway            _esign;
        private readonly ISigningProviderFactory  _providerFactory;
        private readonly IHashService             _hash;
        private readonly IContractAuditService    _audit;
        private readonly IWorkflowService         _workflow;
        private readonly ISystemParameterService  _sysParams;
        private readonly IOtpEmailService         _otpEmail;
        private readonly ISmsSender                _sms;
        private readonly PdfSigningService         _pdfSigner;
        private readonly HtmlToPdfService          _htmlToPdf;
        private readonly IWebHostEnvironment       _env;
        private readonly ILogger<ContractSigningService> _logger;

        public ContractSigningService(
            AppDbContext context, IESignGateway esign,
            ISigningProviderFactory providerFactory, IHashService hash,
            IContractAuditService audit, IWorkflowService workflow,
            ISystemParameterService sysParams, IOtpEmailService otpEmail,
            ISmsSender sms,
            PdfSigningService pdfSigner, HtmlToPdfService htmlToPdf,
            IWebHostEnvironment env,
            ILogger<ContractSigningService> logger)
        {
            _pdfSigner       = pdfSigner;
            _htmlToPdf       = htmlToPdf;
            _env             = env;
            _context         = context;
            _esign           = esign;
            _providerFactory = providerFactory;
            _hash            = hash;
            _audit           = audit;
            _workflow        = workflow;
            _sysParams       = sysParams;
            _otpEmail        = otpEmail;
            _sms             = sms;
            _logger          = logger;
        }

        // ─── Buyer OTP e-sign ─────────────────────────────────────────────────
        public async Task<(bool ok, string message, int requestId)> StartBuyerOtpAsync(
            int contractId, int userId, string? ipAddress, string? channel, string? phoneNumber)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            if (contract == null)
                return (false, "Không tìm thấy hợp đồng.", 0);
            if (!await IsPartyAsync(contract.ProjectId, userId, isBuyer: true))
                return (false, "Bạn không có quyền ký hợp đồng này.", 0);
            if (EContracts.EContractSigning.IsEContract(contract))
                return (false, EContracts.EContractSigning.BlockedMessage, 0);

            if (!await _sysParams.GetBoolAsync(ParameterKeys.SigningTestMode) &&
                contract.StatusId < (int)ContractStatus.ReadyToSign)
                return (false, "Hợp đồng chưa ở trạng thái ReadyToSign.", 0);

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return (false, "Không tìm thấy người dùng.", 0);

            var otpTtl = await _sysParams.GetIntAsync("ESIGN_OTP_TTL_SECONDS", 300);

            // Generate OTP directly (always available, regardless of TestMode)
            var otp = new Random().Next(100000, 999999).ToString();
            var otpHash = HashOtp(otp);
            var challengeRef = $"BUYER-OTP-{otpHash}"; // store hash for verification

            _logger.LogInformation("Step7 Buyer OTP for user {UserId}: {Otp}", userId, otp);

            // Always send OTP via email
            var (sent, sentTo) = await SendSigningOtpAsync(user, otp, "Buyer", contract.ProjectId, channel, phoneNumber);
            if (!sent) return (false, sentTo, 0);

            var req = new ContractSignatureRequest
            {
                ContractId    = contractId,
                UserId        = userId,
                Role          = 1, // Buyer
                SignatureType = (int)ContractSignatureType.BuyerOtpESign,
                Provider      = "OTP",
                StatusId      = (int)ContractSignatureStatus.Pending,
                ChallengeRef  = challengeRef,
                CreatedDate   = DateTime.UtcNow
            };
            _context.ContractSignatureRequests.Add(req);
            await _context.SaveChangesAsync();

            await _audit.AppendAsync("ContractSignatureRequest", req.Id.ToString(),
                "BuyerOtpStarted", new { userId, challengeRef }, userId, ipAddress);

            return (true, $"OTP đã gửi đến {sentTo}. Hiệu lực {otpTtl / 60} phút.", req.Id);
        }

        public async Task<(bool ok, string message)> ConfirmBuyerOtpAsync(
            int requestId, int userId, string otpCode, string? ipAddress, string? userAgent)
        {
            var req = await _context.ContractSignatureRequests.FindAsync(requestId);
            if (req == null || req.UserId != userId || req.StatusId != (int)ContractSignatureStatus.Pending)
                return (false, "Phiên ký không hợp lệ hoặc đã hết hạn. Vui lòng bấm Gửi lại để nhận mã mới.");
            var otpTtl = await _sysParams.GetIntAsync("ESIGN_OTP_TTL_SECONDS", 300);
            if (DateTime.UtcNow > req.CreatedDate.AddSeconds(otpTtl))
                return (false, "Mã OTP đã hết hạn. Vui lòng bấm Gửi lại để nhận mã mới.");
            if (EContracts.EContractSigning.IsEContract(await _context.ProjectContracts.FindAsync(req.ContractId)))
                return (false, EContracts.EContractSigning.BlockedMessage);

            // Verify OTP
            var isTestMode = await _sysParams.GetBoolAsync(ParameterKeys.EsignTestMode);
            bool otpOk;
            if (isTestMode)
            {
                // TestMode: accept any 6-digit code
                otpOk = otpCode.Length == 6 && int.TryParse(otpCode, out _);
            }
            else
            {
                // Production: verify against stored hash in ChallengeRef
                var expectedHash = req.ChallengeRef?.Replace("BUYER-OTP-", "") ?? "";
                otpOk = HashOtp(otpCode) == expectedHash;
            }

            if (!otpOk)
            {
                req.StatusId   = (int)ContractSignatureStatus.Failed;
                req.ErrorCode  = "OTP_INVALID";
                req.ErrorMessage = "Mã OTP không đúng.";
                req.UpdatedDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return (false, "Mã OTP không đúng. Vui lòng bấm Gửi lại để nhận mã mới.");
            }

            // Record signature artifact
            var sig = new ContractSignature
            {
                ContractId         = req.ContractId,
                SignatureRequestId = req.Id,
                UserId             = req.UserId,
                Role               = 1, // Buyer
                SignatureType      = (int)ContractSignatureType.BuyerOtpESign,
                Provider           = "OTP",
                SignedAt           = DateTime.UtcNow,
                VerificationStatus = 1, // Valid
                IPAddress          = ipAddress,
                UserAgent          = userAgent
            };
            _context.ContractSignatures.Add(sig);

            req.StatusId    = (int)ContractSignatureStatus.Completed;
            req.UpdatedDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Check if both parties signed — skip khi TestMode
            var contract2 = await _context.ProjectContracts.FindAsync(req.ContractId);
            var testMode2 = await _sysParams.GetBoolAsync(ParameterKeys.SigningTestMode);
            if (contract2 != null && !testMode2)
                await TryCompleteStep7Async(contract2.ProjectId, req.ContractId);
            else if (testMode2)
                _logger.LogWarning("[TestMode] BuyerOTP signed — TryCompleteStep7 skipped");

            await EnsureOtpSignedPdfAsync(req.ContractId, rebuild: true);

            await _audit.AppendAsync("ContractSignature", sig.Id.ToString(),
                "BuyerSigned", new { userId, ipAddress }, userId, ipAddress);

            return (true, "✅ Buyer đã ký thành công.");
        }

        // ─── Seller OTP e-sign ────────────────────────────────────────────────
        public async Task<(bool ok, string message, int requestId)> StartSellerOtpAsync(
            int contractId, int userId, string? ipAddress, string? channel, string? phoneNumber)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            if (contract == null)
                return (false, "Không tìm thấy hợp đồng.", 0);
            if (!await IsPartyAsync(contract.ProjectId, userId, isBuyer: false))
                return (false, "Bạn không có quyền ký hợp đồng này.", 0);
            if (EContracts.EContractSigning.IsEContract(contract))
                return (false, EContracts.EContractSigning.BlockedMessage, 0);

            if (!await _sysParams.GetBoolAsync(ParameterKeys.SigningTestMode) &&
                contract.StatusId < (int)ContractStatus.ReadyToSign)
                return (false, "Hợp đồng chưa ở trạng thái ReadyToSign.", 0);

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return (false, "Không tìm thấy người dùng.", 0);

            var otpTtl = await _sysParams.GetIntAsync("ESIGN_OTP_TTL_SECONDS", 300);

            var otp = new Random().Next(100000, 999999).ToString();
            var otpHash = HashOtp(otp);
            var challengeRef = $"SELLER-OTP-{otpHash}";

            _logger.LogInformation("Step7 Seller OTP for user {UserId}: {Otp}", userId, otp);

            var (sent, sentTo) = await SendSigningOtpAsync(user, otp, "Seller", contract.ProjectId, channel, phoneNumber);
            if (!sent) return (false, sentTo, 0);

            var req = new ContractSignatureRequest
            {
                ContractId    = contractId,
                UserId        = userId,
                Role          = 2, // Seller
                SignatureType = (int)ContractSignatureType.SellerOtpESign,
                Provider      = "OTP",
                StatusId      = (int)ContractSignatureStatus.Pending,
                ChallengeRef  = challengeRef,
                CreatedDate   = DateTime.UtcNow
            };
            _context.ContractSignatureRequests.Add(req);
            await _context.SaveChangesAsync();

            await _audit.AppendAsync("ContractSignatureRequest", req.Id.ToString(),
                "SellerOtpStarted", new { userId, challengeRef }, userId, ipAddress);

            return (true, $"OTP đã gửi đến {sentTo}. Hiệu lực {otpTtl / 60} phút.", req.Id);
        }

        public async Task<(bool ok, string message)> ConfirmSellerOtpAsync(
            int requestId, int userId, string otpCode, string? ipAddress, string? userAgent)
        {
            var req = await _context.ContractSignatureRequests.FindAsync(requestId);
            if (req == null || req.UserId != userId || req.StatusId != (int)ContractSignatureStatus.Pending)
                return (false, "Phiên ký không hợp lệ hoặc đã hết hạn. Vui lòng bấm Gửi lại để nhận mã mới.");
            var otpTtl = await _sysParams.GetIntAsync("ESIGN_OTP_TTL_SECONDS", 300);
            if (DateTime.UtcNow > req.CreatedDate.AddSeconds(otpTtl))
                return (false, "Mã OTP đã hết hạn. Vui lòng bấm Gửi lại để nhận mã mới.");
            if (EContracts.EContractSigning.IsEContract(await _context.ProjectContracts.FindAsync(req.ContractId)))
                return (false, EContracts.EContractSigning.BlockedMessage);

            var isTestMode = await _sysParams.GetBoolAsync(ParameterKeys.EsignTestMode);
            bool otpOk;
            if (isTestMode)
            {
                otpOk = otpCode.Length == 6 && int.TryParse(otpCode, out _);
            }
            else
            {
                var expectedHash = req.ChallengeRef?.Replace("SELLER-OTP-", "") ?? "";
                otpOk = HashOtp(otpCode) == expectedHash;
            }

            if (!otpOk)
            {
                req.StatusId     = (int)ContractSignatureStatus.Failed;
                req.ErrorCode    = "OTP_INVALID";
                req.ErrorMessage = "Mã OTP không đúng.";
                req.UpdatedDate  = DateTime.UtcNow;
                await _context.SaveChangesAsync();
                return (false, "Mã OTP không đúng. Vui lòng bấm Gửi lại để nhận mã mới.");
            }

            var sig = new ContractSignature
            {
                ContractId         = req.ContractId,
                SignatureRequestId = req.Id,
                UserId             = req.UserId,
                Role               = 2, // Seller
                SignatureType      = (int)ContractSignatureType.SellerOtpESign,
                Provider           = "OTP",
                SignedAt           = DateTime.UtcNow,
                VerificationStatus = 1,
                IPAddress          = ipAddress,
                UserAgent          = userAgent
            };
            _context.ContractSignatures.Add(sig);

            req.StatusId    = (int)ContractSignatureStatus.Completed;
            req.UpdatedDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            // Check if both parties signed — skip khi TestMode
            var contract3 = await _context.ProjectContracts.FindAsync(req.ContractId);
            var testMode3 = await _sysParams.GetBoolAsync(ParameterKeys.SigningTestMode);
            if (contract3 != null && !testMode3)
                await TryCompleteStep7Async(contract3.ProjectId, req.ContractId);
            else if (testMode3)
                _logger.LogWarning("[TestMode] SellerOTP signed — TryCompleteStep7 skipped");

            await EnsureOtpSignedPdfAsync(req.ContractId, rebuild: true);

            await _audit.AppendAsync("ContractSignature", sig.Id.ToString(),
                "SellerSigned", new { userId, ipAddress }, userId, ipAddress);

            return (true, "✅ Seller đã ký thành công.");
        }

        // ─── Seller CA remote signing ─────────────────────────────────────────
        public async Task<(bool ok, string message, int requestId)> StartSellerCAAsync(
            int contractId, int userId, string provider, string callbackUrl, string? ipAddress)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            if (contract == null) return (false, "Không tìm thấy hợp đồng.", 0);
            if (!await IsPartyAsync(contract.ProjectId, userId, isBuyer: false))
                return (false, "Bạn không có quyền ký hợp đồng này.", 0);
            if (!await CanUseRemoteCAAsync())
                return (false, "Ký số từ xa chưa được cấu hình. Vui lòng chọn cách ký khác.", 0);
            if (EContracts.EContractSigning.IsEContract(contract))
                return (false, EContracts.EContractSigning.BlockedMessage, 0);

            if (contract.StatusId < (int)ContractStatus.ReadyToSign)
                return (false, "Hợp đồng chưa ReadyToSign.", 0);

            var caProvider = _providerFactory.Resolve(provider);
            var user = await _context.Users.FindAsync(userId);

            var signer = new SignerInfo
            {
                FullName = user?.FullName ?? "Seller",
                Email    = user?.Email     ?? "",
                Phone    = user?.PhoneNumber ?? ""
            };

            // Get PDF bytes (use HTML snapshot if no file)
            byte[] pdfBytes = Array.Empty<byte>();
            if (!string.IsNullOrEmpty(contract.OriginalFilePath) && File.Exists(contract.OriginalFilePath))
                pdfBytes = await File.ReadAllBytesAsync(contract.OriginalFilePath);

            var callbackSecret = Guid.NewGuid().ToString("N");
            var requestRef = await caProvider.CreateSigningRequestAsync(pdfBytes, signer, callbackUrl);

            var req = new ContractSignatureRequest
            {
                ContractId      = contractId,
                UserId          = userId,
                Role            = 2, // Seller
                SignatureType   = (int)ContractSignatureType.SellerCA_Remote,
                Provider        = provider,
                StatusId        = (int)ContractSignatureStatus.Pending,
                RequestRef      = requestRef,
                CallbackSecret  = callbackSecret,
                CreatedDate     = DateTime.UtcNow
            };
            _context.ContractSignatureRequests.Add(req);

            // Update contract status
            if (contract.StatusId == (int)ContractStatus.ReadyToSign)
            {
                contract.StatusId = (int)ContractStatus.SigningInProgress;
                contract.ModifiedDate = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            await _audit.AppendAsync("ContractSignatureRequest", req.Id.ToString(),
                "SellerCAStarted", new { provider, requestRef }, userId, ipAddress);

            return (true, $"✅ Gửi yêu cầu ký CA tới {provider} thành công. RequestRef: {requestRef}", req.Id);
        }

        // ─── Buyer CA remote signing (enterprise) ─────────────────────────────
        public async Task<(bool ok, string message, int requestId)> StartBuyerCAAsync(
            int contractId, int userId, string provider, string callbackUrl, string? ipAddress)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            if (contract == null) return (false, "Không tìm thấy hợp đồng.", 0);
            if (!await IsPartyAsync(contract.ProjectId, userId, isBuyer: true))
                return (false, "Bạn không có quyền ký hợp đồng này.", 0);
            if (!await CanUseRemoteCAAsync())
                return (false, "Ký số từ xa chưa được cấu hình. Vui lòng chọn cách ký khác.", 0);
            if (EContracts.EContractSigning.IsEContract(contract))
                return (false, EContracts.EContractSigning.BlockedMessage, 0);

            if (contract.StatusId < (int)ContractStatus.ReadyToSign)
                return (false, "Hợp đồng chưa ReadyToSign.", 0);

            var caProvider = _providerFactory.Resolve(provider);
            var user = await _context.Users.FindAsync(userId);

            var signer = new SignerInfo
            {
                FullName = user?.FullName ?? "Buyer",
                Email    = user?.Email     ?? "",
                Phone    = user?.PhoneNumber ?? ""
            };

            byte[] pdfBytes = Array.Empty<byte>();
            if (!string.IsNullOrEmpty(contract.OriginalFilePath) && File.Exists(contract.OriginalFilePath))
                pdfBytes = await File.ReadAllBytesAsync(contract.OriginalFilePath);

            var callbackSecret = Guid.NewGuid().ToString("N");
            var requestRef = await caProvider.CreateSigningRequestAsync(pdfBytes, signer, callbackUrl);

            var req = new ContractSignatureRequest
            {
                ContractId      = contractId,
                UserId          = userId,
                Role            = 1, // Buyer
                SignatureType   = (int)ContractSignatureType.BuyerCA_Remote,
                Provider        = provider,
                StatusId        = (int)ContractSignatureStatus.Pending,
                RequestRef      = requestRef,
                CallbackSecret  = callbackSecret,
                CreatedDate     = DateTime.UtcNow
            };
            _context.ContractSignatureRequests.Add(req);

            if (contract.StatusId == (int)ContractStatus.ReadyToSign)
            {
                contract.StatusId = (int)ContractStatus.SigningInProgress;
                contract.ModifiedDate = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();

            await _audit.AppendAsync("ContractSignatureRequest", req.Id.ToString(),
                "BuyerCAStarted", new { provider, requestRef }, userId, ipAddress);

            return (true, $"✅ Gửi yêu cầu ký CA tới {provider} thành công. RequestRef: {requestRef}", req.Id);
        }

        // ─── CA Provider webhook callback ─────────────────────────────────────
        public async Task<bool> HandleProviderCallbackAsync(
            string provider, string requestRef, string callbackSecret,
            byte[]? signedPdfBytes, string? certSerial, string? certSubject,
            string? certIssuer, string? rawPayload)
        {
            // Phiên ký OTP có RequestRef, CallbackSecret = null: không chặn rỗng thì ai cũng gọi được callback để ký thay
            if (string.IsNullOrEmpty(requestRef) || string.IsNullOrEmpty(callbackSecret))
            {
                _logger.LogWarning("Callback: thiếu RequestRef hoặc CallbackSecret.");
                return false;
            }

            var req = await _context.ContractSignatureRequests
                .FirstOrDefaultAsync(r => r.RequestRef == requestRef && r.Provider == provider
                    && r.StatusId == (int)ContractSignatureStatus.Pending);

            if (req == null)
            {
                _logger.LogWarning("Callback: RequestRef {Ref} not found.", requestRef);
                return false;
            }

            if (req.CallbackSecret != callbackSecret)
            {
                _logger.LogWarning("Callback: Secret mismatch for {Ref}.", requestRef);
                return false;
            }

            var contract = await _context.ProjectContracts.FindAsync(req.ContractId);
            if (contract == null) return false;
            if (EContracts.EContractSigning.IsEContract(contract))
            {
                _logger.LogWarning("Callback: contract {Id} ký qua eContract, bỏ qua callback {Provider}.", contract.Id, provider);
                return false;
            }

            // Save signed file
            string? signedPath  = null;
            string? signedName  = null;
            string? sha256Signed = null;

            if (signedPdfBytes != null && signedPdfBytes.Length > 0)
            {
                var dir = Path.Combine("wwwroot", "uploads", "contracts", $"proj_{contract.ProjectId}", "signed");
                Directory.CreateDirectory(dir);
                signedName = $"signed_{provider}_{requestRef[..8]}_{DateTime.UtcNow:yyyyMMddHHmmss}.pdf";
                signedPath = Path.Combine(dir, signedName);
                await File.WriteAllBytesAsync(signedPath, signedPdfBytes);
                sha256Signed = _hash.ComputeSha256(signedPdfBytes);

                contract.SignedFilePath = signedPath;
                contract.SignedFileName = signedName;
                contract.Sha256Signed   = sha256Signed;
            }

            // Record signature artifact
            var sig = new ContractSignature
            {
                ContractId         = req.ContractId,
                SignatureRequestId = req.Id,
                UserId             = req.UserId,
                Role               = req.Role,
                SignatureType      = req.SignatureType,
                Provider           = provider,
                CertificateSerial  = certSerial,
                CertificateSubject = certSubject,
                CertificateIssuer  = certIssuer,
                SignedHash         = sha256Signed,
                SignedAt           = DateTime.UtcNow,
                VerificationStatus = 1,
                RawProviderPayload = rawPayload
            };
            _context.ContractSignatures.Add(sig);

            req.StatusId    = (int)ContractSignatureStatus.Completed;
            req.UpdatedDate = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            await TryCompleteStep7Async(contract.ProjectId, req.ContractId);

            await _audit.AppendAsync("ContractSignature", sig.Id.ToString(),
                "SellerCASigned", new { provider, requestRef, certSerial }, req.UserId);

            return true;
        }

        // ─── Status polling ───────────────────────────────────────────────────
        public async Task<ContractSigningStatusDto> GetStatusAsync(int contractId)
        {
            var sigs = await _context.ContractSignatures
                .Where(s => s.ContractId == contractId)
                .ToListAsync();

            var buyer  = sigs.FirstOrDefault(s => s.Role == 1);
            var seller = sigs.FirstOrDefault(s => s.Role == 2);

            return new ContractSigningStatusDto
            {
                BuyerSigned    = buyer  != null,
                BuyerSignedAt  = buyer?.SignedAt,
                SellerSigned   = seller != null,
                SellerSignedAt = seller?.SignedAt
            };
        }

        // ─── Complete Step 7 when both signed ─────────────────────────────────
        public async Task<bool> TryCompleteStep7Async(int projectId, int contractId)
        {
            var contract = await _context.ProjectContracts.FindAsync(contractId);
            // Hợp đồng eContract hoàn thành Bước 7 bằng EContractSigningService
            if (EContracts.EContractSigning.IsEContract(contract)) return false;

            var status = await GetStatusAsync(contractId);
            if (!status.FullySigned) return false;

            if (contract != null)
            {
                contract.StatusId    = (int)ContractStatus.FullySigned;
                contract.ModifiedDate = DateTime.UtcNow;
                await _context.SaveChangesAsync();
            }

            await _workflow.CompleteStep(projectId, 7);

            await _audit.AppendAsync("Project", projectId.ToString(), "Step7Completed",
                new { contractId, buyerSigned = true, sellerSigned = true });

            _logger.LogInformation("Step 7 completed for project {Id}.", projectId);
            return true;
        }

        // ─── PDF hợp đồng có khung chữ ký OTP ─────────────────────────────────
        // Luồng OTP không có file ký từ USB/CA → tự sinh PDF từ nội dung hợp đồng (bỏ dòng "bản nháp")
        // rồi chèn khung chữ ký điện tử cho từng bên đã ký OTP.
        public async Task<bool> EnsureOtpSignedPdfAsync(int contractId, bool rebuild = false)
        {
            try
            {
                var contract = await _context.ProjectContracts.FindAsync(contractId);
                if (contract == null) return false;
                if (EContracts.EContractSigning.IsEContract(contract))
                    return !string.IsNullOrEmpty(contract.SignedFilePath) && File.Exists(contract.SignedFilePath);

                bool hasFile = !string.IsNullOrEmpty(contract.SignedFilePath) && File.Exists(contract.SignedFilePath);
                if (hasFile && !rebuild) return true;

                var sigs = await _context.ContractSignatures
                    .Where(s => s.ContractId == contractId)
                    .OrderBy(s => s.SignedAt)
                    .ToListAsync();
                var otpSigs = sigs.Where(s => s.Provider == "OTP").ToList();
                if (otpSigs.Count == 0) return hasFile;

                // Có chữ ký USB/CA và đã có file ký → chỉ chồng thêm chữ ký OTP mới nhất lên file đó
                string sourcePdf;
                string? tempBase = null;
                if (hasFile && sigs.Any(s => s.Provider != "OTP"))
                {
                    sourcePdf = contract.SignedFilePath!;
                    otpSigs = otpSigs.TakeLast(1).ToList();
                }
                else
                {
                    var dir = Path.Combine(_env.WebRootPath, "uploads", "contracts", $"proj_{contract.ProjectId}", "signed");
                    Directory.CreateDirectory(dir);
                    tempBase = Path.Combine(dir, $"otp_base_{contract.Id}_{DateTime.UtcNow:yyyyMMddHHmmssfff}.pdf");

                    var orig = contract.OriginalFilePath;
                    bool uploadedPdf = !string.IsNullOrEmpty(orig) && File.Exists(orig)
                        && orig.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)
                        && !orig.EndsWith("_generated.pdf", StringComparison.OrdinalIgnoreCase);

                    if (!uploadedPdf && !string.IsNullOrEmpty(contract.HtmlContent))
                    {
                        var html = System.Text.RegularExpressions.Regex.Replace(contract.HtmlContent,
                            @"<div class=""watermark"">[\s\S]*?</div>", "");
                        await File.WriteAllBytesAsync(tempBase, _htmlToPdf.Convert(html, contract.Title));
                    }
                    else if (!string.IsNullOrEmpty(orig) && File.Exists(orig) && orig.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(orig, tempBase, true);
                    }
                    else
                    {
                        _logger.LogWarning("EnsureOtpSignedPdf: hợp đồng {Id} không có nội dung để tạo PDF.", contractId);
                        return hasFile;
                    }
                    sourcePdf = tempBase;
                }

                var userIds = otpSigs.Select(s => s.UserId).Distinct().ToList();
                var names = await _context.Users.AsNoTracking()
                    .Where(u => userIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? "");

                var intermediates = new List<string>();
                foreach (var s in otpSigs)
                {
                    var signedAtLocal = s.SignedAt.HasValue
                        ? DateTime.SpecifyKind(s.SignedAt.Value, DateTimeKind.Utc).ToLocalTime()
                        : (DateTime?)null;
                    var output = await _pdfSigner.EmbedVisibleSignatureAsync(
                        sourcePdfPath:    sourcePdf,
                        signatureBytes:   [],
                        certificateBytes: [],
                        certSubject:      $"CN={names.GetValueOrDefault(s.UserId, "")}",
                        certIssuer:       "CN=Mã OTP gửi qua email",
                        certSerial:       $"OTP-{s.Id}" + (string.IsNullOrEmpty(s.IPAddress) ? "" : $" · IP {s.IPAddress}"),
                        role:             s.Role,
                        projectId:        contract.ProjectId,
                        otp:              true,
                        signedAt:         signedAtLocal);
                    if (sourcePdf != contract.SignedFilePath) intermediates.Add(sourcePdf);
                    sourcePdf = output;
                }

                foreach (var f in intermediates.Where(f => f != sourcePdf))
                    try { File.Delete(f); } catch { /* bỏ qua file tạm */ }

                contract.SignedFilePath = sourcePdf;
                contract.SignedFileName = Path.GetFileName(sourcePdf);
                contract.Sha256Signed   = _hash.ComputeSha256(await File.ReadAllBytesAsync(sourcePdf));
                await _context.SaveChangesAsync();

                _logger.LogInformation("EnsureOtpSignedPdf: hợp đồng {Id} → {Path}", contractId, sourcePdf);
                return true;
            }
            catch (Exception ex)
            {
                // Không làm hỏng việc ký nếu tạo PDF lỗi
                _logger.LogError(ex, "EnsureOtpSignedPdf failed for contract {Id}", contractId);
                return false;
            }
        }

        // ─── Helper: hash OTP for storage/comparison ──────────────────────────
        /// <summary>Người ký đúng là bên mua (người tạo hồ sơ) hoặc bên bán đã chọn của hồ sơ.</summary>
        private async Task<bool> IsPartyAsync(int projectId, int userId, bool isBuyer)
        {
            var project = await _context.Projects.FindAsync(projectId);
            return project != null && userId > 0
                && (isBuyer ? project.CreatedBy : project.SelectedSellerId) == userId;
        }

        /// <summary>SIGNING_MODE chưa phải PRODUCTION thì nhà cung cấp chỉ ký giả lập: chỉ cho dùng khi bật SIGNING_TEST_MODE.</summary>
        private async Task<bool> CanUseRemoteCAAsync() =>
            string.Equals((await _sysParams.GetAsync("SIGNING_MODE"))?.Trim(), "PRODUCTION", StringComparison.OrdinalIgnoreCase)
            || await _sysParams.GetBoolAsync(ParameterKeys.SigningTestMode);

        /// <summary>Gửi mã OTP ký hợp đồng theo kênh người dùng chọn (email hoặc sms). ok = true: text là nơi nhận đã che; ok = false: text là lý do.</summary>
        private async Task<(bool ok, string text)> SendSigningOtpAsync(
            ApplicationUser user, string otp, string role, int projectId, string? channel, string? phoneNumber)
        {
            if (string.Equals(channel, "sms", StringComparison.OrdinalIgnoreCase))
            {
                var phone = string.IsNullOrWhiteSpace(user.PhoneNumber) ? phoneNumber?.Trim() : user.PhoneNumber.Trim();
                if (string.IsNullOrEmpty(phone))
                    return (false, "Tài khoản chưa có số điện thoại. Vui lòng nhập số điện thoại nhận OTP.");
                try
                {
                    await _sms.SendAsync(phone, $"[MEKONGX.VN] Mã OTP của bạn trên web mekongx.vn là {otp}");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Step7 OTP SMS failed for user {UserId}", user.Id);
                    return (false, "Không gửi được tin nhắn SMS. Vui lòng thử lại hoặc chọn nhận mã qua email.");
                }
                return (true, "số điện thoại " + (phone.Length > 4 ? new string('*', phone.Length - 4) + phone[^4..] : phone));
            }

            var email    = user.Email ?? "";
            var fullName = user.FullName ?? user.UserName ?? "Người dùng";
            await _otpEmail.SendOtpAsync(email, fullName, otp, role, projectId, "hợp đồng");
            var at = email.IndexOf('@');
            return (true, "email " + (at > 3 ? email[..3] + "***" + email[at..] : email));
        }

        private static string HashOtp(string otp)
        {
            using var sha256 = SHA256.Create();
            var bytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(otp));
            return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
        }
    }
}
