using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Linq;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Localization;
using TechExchangeApp.Services;

namespace TechExchangeApp.Controllers
{
    [Authorize]
    public class ProjectController : Controller
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly Services.IWorkflowService _workflowService;
        private readonly Interfaces.IESignGateway _eSignGateway;
        private readonly Configuration.WorkflowOptions _workflowOptions;
        private readonly IWebHostEnvironment _env;
        private readonly Services.IWorkflowSlaService _sla;

        public ProjectController(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            Services.IWorkflowService workflowService,
            Interfaces.IESignGateway eSignGateway,
            Microsoft.Extensions.Options.IOptions<Configuration.WorkflowOptions> workflowOptions,
            IWebHostEnvironment env,
            Services.IWorkflowSlaService sla)
        {
            _sla = sla;
            _context = context;
            _userManager = userManager;
            _workflowService = workflowService;
            _eSignGateway = eSignGateway;
            _workflowOptions = workflowOptions.Value;
            _env = env;
        }

        // Helper method to get current user ID as int
        private int GetCurrentUserId()
        {
            var userIdString = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userIdString) || !int.TryParse(userIdString, out int userId))
            {
                throw new UnauthorizedAccessException("Invalid user ID");
            }
            return userId;
        }

        // GET: /Project/Workflow/5
        [HttpGet]
        public async Task<IActionResult> Workflow(int id)
        {
            var userId = GetCurrentUserId();
            var isMember = await _context.ProjectMembers.AnyAsync(m => m.ProjectId == id && m.UserId == userId);
            if (!isMember) return Forbid();

            var steps = await _workflowService.GetProjectSteps(id);
            ViewBag.ProjectId = id;
            
            var project = await _context.Projects.FindAsync(id);
            ViewBag.ProjectName = project?.ProjectName;

            return View(steps);
        }

        // GET: /Project
        public IActionResult Index()
        {
            // Không có view Project/Index (gây lỗi 500 — pentest 10/2026); danh sách dự án nằm ở Dashboard
            return RedirectToAction("Index", "Dashboard");
        }

        // GET: /Project/Details/5?step=N
        public async Task<IActionResult> Details(int? id, int? step)
        {
            if (id == null) return NotFound();

            var userId = GetCurrentUserId();
            
            // Try to get project member first
            var member = await _context.ProjectMembers
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.ProjectId == id && m.UserId == userId);

            Project? project = null;
            int userRole = 0; // 0=Unknown, 1=Buyer, 2=Seller, 3=Consultant

            if (member != null)
            {
                // User is a project member
                project = member.Project;
                userRole = member.Role;

                // SECURITY CHECK: For Sellers (Role=2), verify invitation and NDA
                if (member.Role == 2)
                {
                    // Selected seller (SelectedSellerId) bypasses all invitation/NDA gates
                    var project5 = await _context.Projects.FindAsync(id.Value);
                    bool isSelectedSeller = project5?.SelectedSellerId == userId;

                    if (!isSelectedSeller)
                    {
                        // Check invitation for non-selected sellers
                        var invitation = await _context.RFQInvitations
                            .FirstOrDefaultAsync(i => i.ProjectId == id &&
                                                     i.SellerId == userId &&
                                                     i.IsActive);
                        if (invitation == null)
                        {
                            TempData["ErrorMessage"] = I18n.T(HttpContext, "seller.msg.notInvited");
                            return RedirectToAction("InvitedProjects", "Seller");
                        }

                        // Check NDA signature (only for non-selected sellers)
                        var ndaSigned = await _eSignGateway.HasUserSignedProjectNda(id.Value, userId);
                        if (!ndaSigned)
                        {
                            TempData["WarningMessage"] = I18n.T(HttpContext, "seller.msg.ndaRequired");
                            return RedirectToAction("SignNda", "Project", new { projectId = id });
                        }

                        // Update invitation status to Viewed if first time
                        if (invitation.StatusId == 0)
                        {
                            invitation.StatusId = 1; // Viewed
                            invitation.ViewedDate = DateTime.Now;
                            await _context.SaveChangesAsync();
                        }
                    }
                    // SelectedSellerId: skip NDA check — they completed step 2 already

                    // Log seller access
                    await LogProjectAccessAsync(id.Value, userId, "ViewProject");
                }
                else
                {
                    await LogProjectAccessAsync(id.Value, userId, "ViewProject");
                }
            }
            else
            {
                // Not a project member - check if invited seller or selected seller
                var project5b = await _context.Projects.FindAsync(id.Value);
                bool isSelectedSeller2 = project5b?.SelectedSellerId == userId;

                if (isSelectedSeller2)
                {
                    // Selected seller — allow in without invitation or NDA re-check
                    project = project5b;
                    userRole = 2;
                    await LogProjectAccessAsync(id.Value, userId, "ViewProject");
                }
                else
                {
                    var invitation = await _context.RFQInvitations
                        .Include(i => i.Project)
                        .FirstOrDefaultAsync(i => i.ProjectId == id &&
                                                 i.SellerId == userId &&
                                                 i.IsActive);

                    if (invitation != null)
                    {
                        // User is an invited seller
                        project = invitation.Project;
                        userRole = 2; // Seller

                        // Check NDA signature
                        var ndaSigned = await _eSignGateway.HasUserSignedProjectNda(id.Value, userId);
                        if (!ndaSigned)
                        {
                            TempData["WarningMessage"] = I18n.T(HttpContext, "seller.msg.ndaRequired");
                            return RedirectToAction("SignNda", "Project", new { projectId = id });
                        }

                        // Update invitation status to Viewed if first time
                        if (invitation.StatusId == 0)
                        {
                            invitation.StatusId = 1; // Viewed
                            invitation.ViewedDate = DateTime.Now;
                            await _context.SaveChangesAsync();
                        }

                        // Log seller access
                        await LogProjectAccessAsync(id.Value, userId, "ViewProject");
                    }
                    else
                    {
                        // Not a member and not invited - deny access
                        return Forbid();
                    }
                }
            }

            if (project == null) return NotFound();

            // Get step statuses
            var statuses = await GetProjectStepStatuses(id.Value);

            // Bước 2 (NDA) tùy sản phẩm có yêu cầu bảo mật hay không
            var requiresNda = await GetProjectRequiresNda(id.Value);

            // Build step navigation
            var steps = BuildStepNavigation(statuses, requiresNda);

            // Calculate current step (first incomplete step)
            var currentStep = 1;
            for (int i = 0; i < 14; i++)
            {
                if (steps[i].StatusId == 0)
                {
                    currentStep = i + 1;
                    break;
                }
                if (i == 13) currentStep = 14; // All completed
            }

            // Cap to last visible step (steps 8-14 are hidden)
            var maxVisibleStep = steps.Where(s => s.IsVisible).Max(s => s.StepNumber);
            if (currentStep > maxVisibleStep) currentStep = maxVisibleStep;

            // Override with requested step if provided, accessible, and visible
            if (step.HasValue && step.Value >= 1 && step.Value <= maxVisibleStep && steps[step.Value - 1].IsAccessible)
            {
                currentStep = step.Value;
            }

            // Mark current step
            steps[currentStep - 1].IsCurrent = true;

            // Hạn phản hồi của bước đang chờ (tham số WORKFLOW_SLA_HOURS); null nếu bước không có hạn hoặc hồ sơ đã xong
            ViewBag.StepDeadline = (await _sla.GetDeadlinesAsync(new[] { id.Value }, DateTime.Now)).GetValueOrDefault(id.Value);

            // Calculate progress
            var completedCount = statuses.Values.Count(s => s > 0);
            var progressPercent = (int)Math.Round((completedCount / 14.0) * 100);
            var contentStepNumber = currentStep == 6 ? 5 : currentStep;
            var currentStepData = await LoadStepData(id.Value, contentStepNumber, userId, userRole);

            // Load step-specific ViewBag data (mirrors Step action logic)
            if (currentStep == 2)
            {
                var techReq2 = await _context.TechTransferRequests.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.ProjectId == id.Value);
                ViewBag.TechTransfer = techReq2;

                // Nội dung NDA + tên người bán (Bên B) theo sản phẩm CNTB
                await LoadNdaProductInfo(techReq2);

                // Load NDA creator info
                var nda2 = await _context.NDAAgreements.AsNoTracking()
                    .FirstOrDefaultAsync(x => x.ProjectId == id.Value);
                if (nda2?.NguoiTao > 0)
                {
                    var creator2 = await _context.Users.AsNoTracking()
                        .Where(u => u.Id == nda2.NguoiTao)
                        .Select(u => new { u.FullName, u.UserName })
                        .FirstOrDefaultAsync();
                    ViewBag.NdaCreatorName = creator2?.FullName ?? "";
                    ViewBag.NdaCreatorUserName = creator2?.UserName ?? "";
                }
            }
            else if (currentStep == 3)
            {
                ViewBag.LinhVucList = await _context.Categories.AsNoTracking()
                    .Where(c => c.ParentId == 1).OrderBy(c => c.Title)
                    .Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem { Value = c.Title, Text = c.Title })
                    .ToListAsync();
                var techReq3 = await _context.TechTransferRequests.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.ProjectId == id.Value);
                ViewBag.DefaultLinhVuc = techReq3?.LinhVuc ?? "";
                ViewBag.HasFromId = techReq3?.FromId != null;
                ViewBag.AutoMaRFQ = "RFQ-" + DateTime.Now.ToString("yyyyMMddHHmmss");

                // Load invited suppliers
                var rfqForDetails = await _context.RFQRequests.AsNoTracking()
                    .FirstOrDefaultAsync(r => r.ProjectId == id.Value);
                if (rfqForDetails != null)
                {
                    var invitations = await _context.RFQInvitations.AsNoTracking()
                        .Where(i => i.RFQId == rfqForDetails.Id && i.IsActive)
                        .ToListAsync();
                    var invSellerIds = invitations.Select(i => i.SellerId).Distinct().ToList();
                    // Get first NhaCungUng per UserId to avoid duplicates
                    var nccLookup = await _context.NhaCungUngs.AsNoTracking()
                        .Where(n => n.UserId != null && invSellerIds.Contains(n.UserId!.Value))
                        .GroupBy(n => n.UserId!.Value)
                        .Select(g => g.First())
                        .ToDictionaryAsync(n => n.UserId!.Value);
                    var invitedSuppliers = invitations.Select(i => {
                        var ncc = nccLookup.GetValueOrDefault(i.SellerId);
                        return new {
                            FullName = ncc?.FullName ?? "",
                            Email = ncc?.Email ?? "",
                            Phone = ncc?.Phone ?? "",
                            UserName = "",
                            LinhVuc = ncc?.LinhVucId ?? "",
                            i.InvitedDate,
                            i.StatusId,
                            HasProposal = _context.ProposalSubmissions.Any(p => p.ProjectId == id.Value && p.NguoiTao == i.SellerId)
                        };
                    }).ToList();
                    ViewBag.InvitedSuppliers = invitedSuppliers;
                }
            }
            else if (currentStep == 5 || currentStep == 6)
            {
                bool isBuyer5 = project.CreatedBy == userId;
                bool isSelectedSeller5 = project.SelectedSellerId != null && project.SelectedSellerId == userId;
                bool isConsultant5 = await _context.ProjectMembers.AnyAsync(m => m.ProjectId == id.Value && m.UserId == userId && m.Role == 3);

                if (!isBuyer5 && !isSelectedSeller5 && !isConsultant5)
                    return Forbid();

                var existingNeg = currentStepData as TechExchangeApp.Entities.NegotiationForm;
                if (existingNeg == null && project.SelectedSellerId != null)
                {
                    var draft = new TechExchangeApp.Entities.NegotiationForm
                    {
                        ProjectId = id.Value,
                        SellerId = project.SelectedSellerId.Value,
                        StatusId = 1,
                        NguoiTao = userId,
                        NgayTao = DateTime.Now,
                        DieuKhoanThanhToan = "",
                        HinhThucKy = ""
                    };
                    _context.NegotiationForms.Add(draft);
                    await _context.SaveChangesAsync();
                    currentStepData = draft;
                }

                var buyerUser = project.CreatedBy.HasValue
                    ? await _context.Users.AsNoTracking().Where(u => u.Id == project.CreatedBy.Value).Select(u => u.FullName ?? u.UserName).FirstOrDefaultAsync()
                    : null;
                var sellerUser = project.SelectedSellerId.HasValue
                    ? await _context.Users.AsNoTracking().Where(u => u.Id == project.SelectedSellerId.Value).Select(u => u.FullName ?? u.UserName).FirstOrDefaultAsync()
                    : null;
                ViewBag.BuyerName = buyerUser ?? "Buyer";
                ViewBag.SellerName = sellerUser ?? "Seller";
            }
            else if (currentStep == 7)
            {
                ViewBag.IsBuyer  = project.CreatedBy == userId;
                ViewBag.IsSeller = project.SelectedSellerId == userId;

                var ct7d = await _context.ProjectContracts
                    .Where(x => x.ProjectId == id.Value && x.IsActive)
                    .OrderByDescending(x => x.VersionNumber)
                    .FirstOrDefaultAsync();
                if (ct7d != null && ct7d.StatusId >= (int)TechExchangeApp.Enums.ContractStatus.ReadyToSign)
                {
                    var signing7 = HttpContext.RequestServices.GetService<TechExchangeApp.Interfaces.IContractSigningService>();
                    var sysParams7 = HttpContext.RequestServices.GetService<TechExchangeApp.Interfaces.ISystemParameterService>();
                    if (signing7 != null)
                        ViewBag.SigningStatus = await signing7.GetStatusAsync(ct7d.Id);
                    ViewBag.Provider = sysParams7 != null ? (await sysParams7.GetAsync("SIGNING_PROVIDER_DEFAULT") ?? "VNPT") : "VNPT";
                    ViewBag.AuditLogs = await _context.ContractAuditLogs
                        .Where(l => l.EntityId == ct7d.Id.ToString())
                        .OrderByDescending(l => l.CreatedDate)
                        .Take(20)
                        .ToListAsync();
                }
            }

            var viewModel = new TechExchangeApp.ViewModel.ProjectDetailWithStepsVm
            {
                Project = project,
                Steps = steps,
                CurrentStep = currentStep,
                UserRole = userRole,
                ProgressPercent = progressPercent,
                CurrentStepData = currentStepData
            };

            return View(viewModel);
        }

        // GET: /Project/SignNda?projectId=7
        [HttpGet]
        public async Task<IActionResult> SignNda(int projectId)
        {
            var userId = GetCurrentUserId();

            // SelectedSellerId bypasses invitation check for SignNda
            var projectForCheck = await _context.Projects.FindAsync(projectId);
            bool isSelectedSeller = projectForCheck?.SelectedSellerId == userId;

            if (!isSelectedSeller)
            {
                // Guard 1: Check if user has invitation
                var invitation = await _context.RFQInvitations
                    .Include(i => i.Project)
                    .Include(i => i.RFQRequest)
                    .FirstOrDefaultAsync(i => i.ProjectId == projectId &&
                                             i.SellerId == userId &&
                                             i.IsActive);

                if (invitation == null)
                {
                    TempData["ErrorMessage"] = I18n.T(HttpContext, "seller.msg.notInvited");
                    return RedirectToAction("InvitedProjects", "Seller");
                }

                // Guard 2: Check if already signed
                var alreadySigned = await _eSignGateway.HasUserSignedProjectNda(projectId, userId);
                if (alreadySigned)
                {
                    TempData["InfoMessage"] = I18n.T(HttpContext, "proj.msg.ndaAlreadySigned");
                    return RedirectToAction("Details", "Project", new { id = projectId });
                }

                // Guard 3: Check deadline
                if (invitation.RFQRequest?.HanChotNopHoSo < DateTime.Now)
                {
                    TempData["ErrorMessage"] = I18n.T(HttpContext, "proj.msg.deadlinePassedNda");
                    return RedirectToAction("InvitedProjects", "Seller");
                }

                // Pass data to view
                ViewBag.ProjectId = projectId;
                ViewBag.ProjectName = invitation.Project?.ProjectName;
                ViewBag.Deadline = invitation.RFQRequest?.HanChotNopHoSo;
            }
            else
            {
                // SelectedSellerId: check if already signed, if so redirect to Details
                var alreadySigned = await _eSignGateway.HasUserSignedProjectNda(projectId, userId);
                if (alreadySigned)
                {
                    return RedirectToAction("Details", "Project", new { id = projectId });
                }

                ViewBag.ProjectId = projectId;
                ViewBag.ProjectName = projectForCheck?.ProjectName;
            }

            return View();
        }

        // POST: /Project/SignNda
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SignNda(int projectId, string agreementText)
        {
            var userId = GetCurrentUserId();

            try
            {
                // Guard 1: Check invitation
                var invitation = await _context.RFQInvitations
                    .Include(i => i.RFQRequest)
                    .FirstOrDefaultAsync(i => i.ProjectId == projectId && 
                                             i.SellerId == userId && 
                                             i.IsActive);

                if (invitation == null)
                {
                    TempData["ErrorMessage"] = I18n.T(HttpContext, "seller.msg.notInvited");
                    return RedirectToAction("InvitedProjects", "Seller");
                }

                // Guard 2: Check if already signed
                var alreadySigned = await _eSignGateway.HasUserSignedProjectNda(projectId, userId);
                if (alreadySigned)
                {
                    TempData["InfoMessage"] = I18n.T(HttpContext, "proj.msg.ndaAlreadySigned");
                    return RedirectToAction("InvitedProjects", "Seller");
                }

                // Guard 3: Check deadline
                if (invitation.RFQRequest?.HanChotNopHoSo < DateTime.Now)
                {
                    TempData["ErrorMessage"] = I18n.T(HttpContext, "proj.msg.deadlinePassed");
                    return RedirectToAction("InvitedProjects", "Seller");
                }

                // Create NDA document via E-Sign gateway
                var document = await _eSignGateway.CreateDocumentAsync(
                    projectId, 
                    1, // DocType: 1 = NDA
                    $"NDA - Project {projectId} - Seller {userId}",
                    userId
                );

                // Sign the document
                await _eSignGateway.SignDocumentAsync(
                    document.Id,
                    userId,
                    "Seller",
                    HttpContext.Connection.RemoteIpAddress?.ToString(),
                    HttpContext.Request.Headers["User-Agent"].ToString()
                );

                // Log the action
                await LogProjectAccessAsync(projectId, userId, "SignNda", $"DocumentId: {document.Id}");

                TempData["SuccessMessage"] = I18n.T(HttpContext, "proj.msg.ndaSignSuccess");
                return RedirectToAction("InvitedProjects", "Seller");
            }
            catch (Exception ex)
            {
                TempData["ErrorMessage"] = I18n.T(HttpContext, "proj.err.ndaSignPrefix") + " " + ex.Message;
                return RedirectToAction("SignNda", new { projectId });
            }
        }

        // Helper: Log project access for audit trail
        private async Task LogProjectAccessAsync(int projectId, int userId, string action, string? additionalData = null)
        {
            var log = new TechExchangeApp.Entities.ProjectAccessLog
            {
                ProjectId = projectId,
                UserId = userId,
                Action = action,
                Timestamp = DateTime.Now,
                IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                UserAgent = HttpContext.Request.Headers["User-Agent"].ToString(),
                AdditionalData = additionalData
            };
            _context.ProjectAccessLogs.Add(log);
            await _context.SaveChangesAsync();
        }

        // Helper: Get step statuses
        private async Task<Dictionary<string, int>> GetProjectStepStatuses(int projectId)
        {
            var statuses = new Dictionary<string, int>();

            var tech = await _context.TechTransferRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["TechTransfer"] = tech?.StatusId ?? 0;

            var nda = await _context.NDAAgreements.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            // NDA is completed when user has agreed to terms
            statuses["NDA"] = (nda != null && nda.DaDongY) ? 2 : (nda != null ? 1 : 0);

            var rfq = await _context.RFQRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["RFQ"] = rfq?.StatusId ?? 0;

            var proposal = await _context.ProposalSubmissions.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Proposal"] = proposal?.StatusId ?? 0;

            var negotiation = await _context.NegotiationForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Negotiation"] = negotiation?.StatusId ?? 0;

            var legalReview = await _context.LegalReviewForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            // Step 6 uses ProjectContracts, not LegalReviewForms – derive status from contract
            var contractForStatus = await _context.ProjectContracts
                .Where(x => x.ProjectId == projectId && x.IsActive)
                .OrderByDescending(x => x.VersionNumber)
                .FirstOrDefaultAsync();
            statuses["LegalReview"] = contractForStatus != null ? contractForStatus.StatusId : (legalReview?.StatusId ?? 0);

            statuses["Signing"] = contractForStatus?.StatusId ?? 0;

            var payment = await _context.AdvancePaymentConfirmations.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["AdvancePayment"] = payment?.StatusId ?? 0;

            var pilotTest = await _context.PilotTestReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["PilotTest"] = pilotTest?.StatusId ?? 0;

            var handover = await _context.HandoverReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Handover"] = handover?.StatusId ?? 0;

            var training = await _context.TrainingHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Training"] = training?.StatusId ?? 0;

            var techDoc = await _context.TechnicalDocHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["TechDoc"] = techDoc?.StatusId ?? 0;

            var acceptance = await _context.AcceptanceReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Acceptance"] = acceptance?.StatusId ?? 0;

            var liquidation = await _context.LiquidationReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            statuses["Liquidation"] = liquidation?.StatusId ?? 0;

            return statuses;
        }

        // Helper: Nạp dữ liệu NDA của bước 2 theo sản phẩm CNTB nguồn.
        // Đặt ViewBag.NdaContent (nội dung riêng của sản phẩm, nếu có) và ViewBag.NdaBenB (tên người bán).
        private async Task LoadNdaProductInfo(TechExchangeApp.Entities.TechTransferRequest? techReq)
        {
            const string sanFallback = "Trung tâm Thông tin, Thống kê và Ứng dụng tiến bộ khoa học công nghệ";
            string? productNda = null;
            string benB = sanFallback;

            if (techReq?.FromId != null && (techReq.TypeData ?? 1) == 1)
            {
                var product = await _context.SanPhamCNTBs.AsNoTracking()
                    .Where(p => p.ID == techReq.FromId.Value)
                    .Select(p => new { p.NDAContent, p.NCUId, p.OwnerType, p.HoTen })
                    .FirstOrDefaultAsync();

                if (product != null)
                {
                    if (!string.IsNullOrWhiteSpace(product.NDAContent))
                        productNda = product.NDAContent;

                    // Tên người bán (Bên B): đơn vị (NhaCungUng) hoặc cá nhân (HoTen)
                    string? seller = null;
                    if (product.OwnerType == 1 && product.NCUId != null)
                    {
                        seller = await _context.NhaCungUngs.AsNoTracking()
                            .Where(n => n.CungUngId == product.NCUId.Value)
                            .Select(n => n.FullName)
                            .FirstOrDefaultAsync();
                    }
                    if (string.IsNullOrWhiteSpace(seller)) seller = product.HoTen;
                    if (!string.IsNullOrWhiteSpace(seller)) benB = seller!;
                }
            }

            // Nội dung riêng của sản phẩm; nếu trống thì dùng mẫu chuẩn của Sàn
            // (file wwwroot/templates/nda-standard.html).
            ViewBag.IsProductNda = !string.IsNullOrWhiteSpace(productNda);
            ViewBag.NdaContent = !string.IsNullOrWhiteSpace(productNda)
                ? productNda
                : await ReadNdaStandardTemplateAsync();
            ViewBag.NdaBenB = benB;
        }

        // Đọc mẫu NDA chuẩn của Sàn từ file tĩnh wwwroot/templates/nda-standard.html.
        private async Task<string> ReadNdaStandardTemplateAsync()
        {
            try
            {
                var path = System.IO.Path.Combine(_env.WebRootPath, "templates", "nda-standard.html");
                if (System.IO.File.Exists(path))
                    return await System.IO.File.ReadAllTextAsync(path);
            }
            catch { /* dùng chuỗi rỗng nếu không đọc được file */ }
            return string.Empty;
        }

        // Helper: Bước 2 (NDA) có áp dụng cho hồ sơ không, suy từ cấu hình bảo mật ban đầu của sản phẩm CNTB nguồn.
        private async Task<bool> GetProjectRequiresNda(int projectId)
        {
            var tech = await _context.TechTransferRequests.AsNoTracking()
                .Where(x => x.ProjectId == projectId)
                .Select(x => new { x.FromId, x.TypeData })
                .FirstOrDefaultAsync();

            // Chỉ suy cờ NDA từ sản phẩm CNTB (TypeData == 1). Mặc định khi chưa cấu hình: các bên chưa yêu cầu NDA.
            if (tech?.FromId == null || (tech.TypeData ?? 1) != 1) return false;

            var requires = await _context.SanPhamCNTBs.AsNoTracking()
                .Where(p => p.ID == tech.FromId.Value)
                .Select(p => p.RequiresNDA)
                .FirstOrDefaultAsync();

            return requires == true;
        }

        // Helper: Build step navigation list
        private List<TechExchangeApp.ViewModel.ProjectStepNavVm> BuildStepNavigation(Dictionary<string, int> statuses, bool requiresNda = true)
        {
            // Tên bước lấy từ key workflow.step.{n} để _ProjectStepsNav hiển thị đúng ngôn ngữ.
            string StepName(int n) => I18n.T(HttpContext, $"workflow.step.{n}");

            var steps = new List<TechExchangeApp.ViewModel.ProjectStepNavVm>
            {
                new() { StepNumber = 1, StepName = StepName(1), StatusId = statuses["TechTransfer"], ControllerName = "TechTransfer", ActionName = "Details", IsAccessible = true },
                new() { StepNumber = 2, StepName = StepName(2), StatusId = statuses["NDA"], ControllerName = "NDA", ActionName = "Create", IsAccessible = statuses["TechTransfer"] > 0 },
                new() { StepNumber = 3, StepName = StepName(3), StatusId = statuses["RFQ"], ControllerName = "RFQ", ActionName = "Create", IsAccessible = statuses["NDA"] > 0 },
                new() { StepNumber = 4, StepName = StepName(4), StatusId = statuses["Proposal"], ControllerName = "Proposal", ActionName = "Index", IsAccessible = statuses["RFQ"] > 0 },
                new() { StepNumber = 5, StepName = StepName(5), StatusId = statuses["Negotiation"], ControllerName = "Negotiation", ActionName = "Create", IsAccessible = statuses["Proposal"] > 0 },
                new() { StepNumber = 6, StepName = StepName(6), StatusId = statuses["LegalReview"], ControllerName = "LegalReview", ActionName = "Create", IsAccessible = statuses["Negotiation"] > 0 },
                new() { StepNumber = 7, StepName = StepName(7), StatusId = statuses["Signing"], ControllerName = "Signing", ActionName = "Index", IsAccessible = statuses["LegalReview"] > 0 },
                new() { StepNumber = 8, StepName = StepName(8), StatusId = statuses["AdvancePayment"], ControllerName = "AdvancePayment", ActionName = "Create", IsAccessible = statuses["Signing"] >= 5 },
                new() { StepNumber = 9, StepName = StepName(9), StatusId = statuses["PilotTest"], ControllerName = "PilotTest", ActionName = "Create", IsAccessible = statuses["AdvancePayment"] > 0 },
                new() { StepNumber = 10, StepName = StepName(10), StatusId = statuses["Handover"], ControllerName = "Handover", ActionName = "Create", IsAccessible = statuses["PilotTest"] > 0 },
                new() { StepNumber = 11, StepName = StepName(11), StatusId = statuses["Training"], ControllerName = "Training", ActionName = "Create", IsAccessible = statuses["Handover"] > 0 },
                new() { StepNumber = 12, StepName = StepName(12), StatusId = statuses["TechDoc"], ControllerName = "TechDoc", ActionName = "Create", IsAccessible = statuses["Training"] > 0 },
                new() { StepNumber = 13, StepName = StepName(13), StatusId = statuses["Acceptance"], ControllerName = "Acceptance", ActionName = "Create", IsAccessible = statuses["TechDoc"] > 0 },
                new() { StepNumber = 14, StepName = StepName(14), StatusId = statuses["Liquidation"], ControllerName = "Liquidation", ActionName = "Create", IsAccessible = statuses["Acceptance"] > 0 }
            };

            // Bước 2 (NDA) chỉ áp dụng khi có yêu cầu thỏa thuận bảo mật từ cấu hình ban đầu hoặc các bên.
            // Nếu không yêu cầu: đánh dấu "Không áp dụng", coi như đã xử lý (mở khoá bước sau, tính vào tiến độ)
            // và cho bước 3 (RFQ) mở khoá trực tiếp từ bước 1.
            if (!requiresNda)
            {
                steps[1].IsNotApplicable = true;
                steps[1].StatusId = 2; // đã xử lý (không áp dụng) -> không chặn luồng, không bị chọn làm bước hiện tại
                steps[2].IsAccessible = statuses["TechTransfer"] > 0; // RFQ mở khoá ngay sau bước 1
            }

            // Chủ đầu tư quyết định số bước hiển thị qua tham số hệ thống WORKFLOW_VISIBLE_STEPS (ví dụ 7, 10 hoặc 14).
            // Các bước vượt quá số hiển thị vẫn giữ trong danh sách (lưu vết đầy đủ) nhưng ẩn trên giao diện.
            foreach (var s in steps)
            {
                s.IsVisible = _workflowOptions.IsStepVisible(s.StepNumber);
            }

            return steps;
        }

        // GET: /Project/Step - AJAX endpoint for loading step content
        [HttpGet]
        public async Task<IActionResult> Step(int projectId, int stepNumber)
        {
            // Validate project exists and user has access
            var userId = GetCurrentUserId();
            var member = await _context.ProjectMembers
                .Include(m => m.Project)
                .FirstOrDefaultAsync(m => m.ProjectId == projectId && m.UserId == userId && m.IsActive);
            
            // Fallback: if not in ProjectMembers, check if user is project creator (buyer)
            if (member == null)
            {
                var project = await _context.Projects
                    .FirstOrDefaultAsync(p => p.Id == projectId && p.CreatedBy == userId);
                if (project == null) return Forbid();
                
                // Treat project creator as buyer (Role=1)
                member = new TechExchangeApp.Entities.ProjectMember
                {
                    ProjectId = projectId,
                    UserId = userId,
                    Role = 1, // Buyer
                    IsActive = true,
                    Project = project
                };
            }
            
            // Validate step number
            if (stepNumber < 1 || stepNumber > 14) return BadRequest("Invalid step number");
            
            // Get step statuses
            var statuses = await GetProjectStepStatuses(projectId);
            var requiresNda = await GetProjectRequiresNda(projectId);
            var steps = BuildStepNavigation(statuses, requiresNda);
            
            // Determine current step (first incomplete)
            var currentStep = 1;
            for (int i = 0; i < 14; i++)
            {
                if (steps[i].StatusId == 0)
                {
                    currentStep = i + 1;
                    break;
                }
                if (i == 13) currentStep = 14; // All complete
            }

            // Cap to last visible step (steps 8-14 are hidden)
            var maxVisibleStep = steps.Where(s => s.IsVisible).Max(s => s.StepNumber);
            if (currentStep > maxVisibleStep) currentStep = maxVisibleStep;
            if (stepNumber > maxVisibleStep) stepNumber = maxVisibleStep;
            
            // Validate access - can't skip ahead (but allow if step is accessible)
            if (stepNumber > currentStep && !steps[stepNumber - 1].IsAccessible)
            {
                // Return current step instead
                stepNumber = currentStep;
            }
            
            var contentStepNumber = stepNumber == 6 ? 5 : stepNumber;

            // Build model for partial view
            var model = new TechExchangeApp.ViewModel.StepContentVm
            {
                ProjectId = projectId,
                StepNumber = contentStepNumber,
                StepName = stepNumber == 5 || stepNumber == 6
                    ? I18n.T(HttpContext, "dash.step.5")
                    : steps[stepNumber - 1].StepName,
                Project = member.Project,
                UserRole = member.Role,
                Steps = steps,
                CurrentStep = currentStep
            };
            
            // Load step-specific data for inline display
            model.StepData = await LoadStepData(projectId, contentStepNumber, userId, member.Role);
            
            // Special handling for Step 2 (NDA) - Load TechTransfer for BenA display + creator info
            if (stepNumber == 2)
            {
                var techReq = await _context.TechTransferRequests.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.ProjectId == projectId);
                ViewBag.TechTransfer = techReq;

                // Nội dung NDA + tên người bán (Bên B) theo sản phẩm CNTB
                await LoadNdaProductInfo(techReq);

                // Load NDA creator info
                var ndaData = model.StepData as TechExchangeApp.Entities.NDAAgreement;
                if (ndaData?.NguoiTao > 0)
                {
                    var creator = await _context.Users.AsNoTracking()
                        .Where(u => u.Id == ndaData.NguoiTao)
                        .Select(u => new { u.FullName, u.UserName })
                        .FirstOrDefaultAsync();
                    ViewBag.NdaCreatorName = creator?.FullName ?? "";
                    ViewBag.NdaCreatorUserName = creator?.UserName ?? "";
                }
            }
            
            // Special handling for Step 3 (RFQ) - Load categories and supplier data
            if (stepNumber == 3)
            {
                // Load LinhVuc categories for search filter
                ViewBag.LinhVucList = await _context.Categories.AsNoTracking()
                    .Where(c => c.ParentId == 1)
                    .OrderBy(c => c.Title)
                    .Select(c => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                    {
                        Value = c.Title,
                        Text = c.Title
                    })
                    .ToListAsync();

                // Get TechTransfer's LinhVuc as default filter
                var techTransfer = await _context.TechTransferRequests.AsNoTracking()
                    .FirstOrDefaultAsync(t => t.ProjectId == projectId);
                ViewBag.DefaultLinhVuc = techTransfer?.LinhVuc ?? "";
                ViewBag.HasFromId = techTransfer?.FromId != null;

                // Auto-generate MaRFQ for creation form
                ViewBag.AutoMaRFQ = "RFQ-" + DateTime.Now.ToString("yyyyMMddHHmmss");

                // Load invited suppliers for this RFQ
                var rfqData = model.StepData as RFQRequest;
                if (rfqData != null)
                {
                    var invitations = await _context.RFQInvitations
                        .Where(i => i.RFQId == rfqData.Id && i.IsActive)
                        .ToListAsync();
                    var invSellerIds2 = invitations.Select(i => i.SellerId).Distinct().ToList();
                    // Get first NhaCungUng per UserId to avoid duplicates
                    var nccLookup2 = await _context.NhaCungUngs.AsNoTracking()
                        .Where(n => n.UserId != null && invSellerIds2.Contains(n.UserId!.Value))
                        .GroupBy(n => n.UserId!.Value)
                        .Select(g => g.First())
                        .ToDictionaryAsync(n => n.UserId!.Value);

                    // Resolve usernames
                    var invUserNames = await _context.Users.AsNoTracking()
                        .Where(u => invSellerIds2.Contains(u.Id))
                        .ToDictionaryAsync(u => u.Id, u => u.UserName ?? "");

                    // Resolve LinhVucId to category names
                    var allInvCatIds = nccLookup2.Values
                        .SelectMany(n => (n.LinhVucId ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
                        .Where(id => int.TryParse(id, out _))
                        .Select(int.Parse)
                        .Distinct()
                        .ToList();
                    var invCatNames = allInvCatIds.Any()
                        ? await _context.Categories.AsNoTracking()
                            .Where(c => allInvCatIds.Contains(c.CatId))
                            .ToDictionaryAsync(c => c.CatId, c => c.Title ?? "")
                        : new Dictionary<int, string>();

                    var invitedWithProposals = invitations.Select(inv => {
                        var ncc = nccLookup2.GetValueOrDefault(inv.SellerId);
                        var linhVucStr = ncc?.LinhVucId ?? "";
                        return new {
                            inv.Id,
                            inv.SellerId,
                            inv.InvitedDate,
                            inv.StatusId,
                            inv.ViewedDate,
                            inv.ResponseDate,
                            FullName = ncc?.FullName ?? "",
                            Email = ncc?.Email ?? "",
                            Phone = ncc?.Phone ?? "",
                            UserName = invUserNames.GetValueOrDefault(inv.SellerId, ""),
                            LinhVuc = string.Join(", ", linhVucStr
                                .Split(';', StringSplitOptions.RemoveEmptyEntries)
                                .Where(id => int.TryParse(id, out _))
                                .Select(int.Parse)
                                .Where(id => invCatNames.ContainsKey(id))
                                .Select(id => invCatNames[id])),
                            HasProposal = _context.ProposalSubmissions
                                .Any(p => p.ProjectId == projectId && p.NguoiTao == inv.SellerId)
                        };
                    }).ToList();

                    ViewBag.InvitedSuppliers = invitedWithProposals;
                }
            }
            
            // Special handling for Step 5 (Negotiation) - Access control + Auto-create
            if (stepNumber == 5 || stepNumber == 6)
            {
                var project5 = await _context.Projects.FindAsync(projectId);
                bool isBuyer5 = project5?.CreatedBy == userId;
                bool isSelectedSeller5 = project5?.SelectedSellerId != null && project5.SelectedSellerId == userId;
                bool isConsultant5 = await _context.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId && m.Role == 3);

                if (!isBuyer5 && !isSelectedSeller5 && !isConsultant5)
                    return Forbid();

                // Auto-create NegotiationForm draft if not exists
                var existingNeg = await _context.NegotiationForms
                    .FirstOrDefaultAsync(x => x.ProjectId == projectId);
                if (existingNeg == null && project5?.SelectedSellerId != null)
                {
                    var draft = new TechExchangeApp.Entities.NegotiationForm
                    {
                        ProjectId = projectId,
                        SellerId = project5.SelectedSellerId.Value,
                        StatusId = 1, // Draft
                        NguoiTao = userId,
                        NgayTao = DateTime.Now,
                        DieuKhoanThanhToan = "",
                        HinhThucKy = ""
                    };
                    _context.NegotiationForms.Add(draft);
                    await _context.SaveChangesAsync();
                    // Reload StepData after auto-create
                    model.StepData = draft;
                }

                // Pass buyer/seller names for display
                if (project5 != null)
                {
                    var buyerUser = project5.CreatedBy.HasValue
                        ? await _context.Users.AsNoTracking().Where(u => u.Id == project5.CreatedBy.Value).Select(u => u.FullName ?? u.UserName).FirstOrDefaultAsync()
                        : null;
                    var sellerUser = project5.SelectedSellerId.HasValue
                        ? await _context.Users.AsNoTracking().Where(u => u.Id == project5.SelectedSellerId.Value).Select(u => u.FullName ?? u.UserName).FirstOrDefaultAsync()
                        : null;
                    ViewBag.BuyerName = buyerUser ?? "Buyer";
                    ViewBag.SellerName = sellerUser ?? "Seller";
                }
            }
            // Special handling for Step 7 (Signing) - Load signing data inline
            if (stepNumber == 7)
            {
                var proj7 = await _context.Projects.FindAsync(projectId);
                if (proj7 != null)
                {
                    bool isBuyer7  = proj7.CreatedBy == userId;
                    bool isSeller7 = proj7.SelectedSellerId == userId;
                    ViewBag.IsBuyer  = isBuyer7;
                    ViewBag.IsSeller = isSeller7;

                    var ct7 = model.StepData as ProjectContract;
                    if (ct7 != null && ct7.StatusId >= (int)TechExchangeApp.Enums.ContractStatus.ReadyToSign)
                    {
                        var signing = HttpContext.RequestServices.GetService<TechExchangeApp.Interfaces.IContractSigningService>();
                        var sysParams = HttpContext.RequestServices.GetService<TechExchangeApp.Interfaces.ISystemParameterService>();
                        if (signing != null)
                            ViewBag.SigningStatus = await signing.GetStatusAsync(ct7.Id);
                        ViewBag.Provider = sysParams != null ? (await sysParams.GetAsync("SIGNING_PROVIDER_DEFAULT") ?? "VNPT") : "VNPT";

                        ViewBag.AuditLogs = await _context.ContractAuditLogs
                            .Where(l => l.EntityId == ct7.Id.ToString())
                            .OrderByDescending(l => l.CreatedDate)
                            .Take(20)
                            .ToListAsync();
                    }
                }
            }

            // Return appropriate partial view
            var partialName = stepNumber == 5 || stepNumber == 6
                ? "Steps/_Step5Combined"
                : $"Steps/_Step{stepNumber}";
            return PartialView(partialName, model);
        }

        // Helper: Load step-specific data
        private async Task<object?> LoadStepData(int projectId, int stepNumber, int userId = 0, int userRole = 0)
        {
            return stepNumber switch
            {
                1 => await _context.TechTransferRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                2 => await _context.NDAAgreements.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                3 => await _context.RFQRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                // Step 4: For sellers (Role=2), load THEIR OWN proposal. For buyers/consultants, load first.
                4 => userRole == 2
                    ? await _context.ProposalSubmissions.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.NguoiTao == userId)
                    : await _context.ProposalSubmissions.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                5 => await _context.NegotiationForms.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                6 => await _context.LegalReviewForms.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                7 => await _context.ProjectContracts.FirstOrDefaultAsync(x => x.ProjectId == projectId && x.IsActive),
                8 => await _context.AdvancePaymentConfirmations.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                9 => await _context.PilotTestReports.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                10 => await _context.HandoverReports.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                11 => await _context.TrainingHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                12 => await _context.TechnicalDocHandovers.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                13 => await _context.AcceptanceReports.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                14 => await _context.LiquidationReports.FirstOrDefaultAsync(x => x.ProjectId == projectId),
                _ => null
            };
        }

        // POST: /Project/UpdateStepData - AJAX endpoint for updating step data
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStepData(int projectId, int stepNumber, IFormCollection form)
        {
            try
            {
                // Validate project exists and user has access
                var userId = GetCurrentUserId();
                var isMember = await _context.ProjectMembers.AnyAsync(m => m.ProjectId == projectId && m.UserId == userId);
                
                if (!isMember) return Json(new { success = false, message = I18n.T(HttpContext, "proj.err.noPermission") });
                
                // Convert IFormCollection to Dictionary for helper methods
                var formData = form.Keys.ToDictionary(k => k, k => form[k].ToString());
                
                // Update based on step number
                bool success = stepNumber switch
                {
                    1 => await UpdateTechTransferData(projectId, formData, userId),
                    2 => await UpdateNDAData(projectId, formData, userId),
                    3 => await UpdateRFQData(projectId, formData, userId),
                    4 => await UpdateProposalData(projectId, formData, userId),
                    5 => await UpdateNegotiationData(projectId, formData, userId),
                    6 => false, // TODO: Implement UpdateLegalReviewData
                    7 => await UpdateEContractData(projectId, formData, userId),
                    8 => await UpdateAdvancePaymentData(projectId, formData, userId),
                    9 => false, // TODO: Implement UpdatePilotTestData
                    10 => await UpdateHandoverData(projectId, formData, userId),
                    11 => false, // TODO: Implement UpdateTrainingData
                    12 => false, // TODO: Implement UpdateTechDocData
                    13 => await UpdateAcceptanceData(projectId, formData, userId),
                    14 => await UpdateLiquidationData(projectId, formData, userId),
                    _ => false
                };
                
                if (success)
                {
                    return Json(new { success = true, message = I18n.T(HttpContext, "proj.msg.updateSuccess") });
                }
                else
                {
                    return Json(new { success = false, message = I18n.T(HttpContext, "proj.err.noDataToUpdate") });
                }
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = I18n.T(HttpContext, "proj.err.prefix") + " " + ex.Message });
            }
        }

        // Helper: Update TechTransfer data
        private async Task<bool> UpdateTechTransferData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.TechTransferRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            entity.HoTen = formData.GetValueOrDefault("HoTen", entity.HoTen);
            entity.ChucVu = formData.GetValueOrDefault("ChucVu");
            entity.DonVi = formData.GetValueOrDefault("DonVi");
            entity.DiaChi = formData.GetValueOrDefault("DiaChi");
            entity.DienThoai = formData.GetValueOrDefault("DienThoai", entity.DienThoai);
            entity.Email = formData.GetValueOrDefault("Email", entity.Email);
            entity.TenCongNghe = formData.GetValueOrDefault("TenCongNghe", entity.TenCongNghe);
            entity.LinhVuc = formData.GetValueOrDefault("LinhVuc");
            entity.MoTaNhuCau = formData.GetValueOrDefault("MoTaNhuCau", entity.MoTaNhuCau);
            
            if (formData.ContainsKey("NganSachDuKien") && decimal.TryParse(formData["NganSachDuKien"], out decimal budget))
            {
                entity.NganSachDuKien = budget;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update NDA data
        private async Task<bool> UpdateNDAData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.NDAAgreements.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            entity.BenA = formData.GetValueOrDefault("BenA", entity.BenA);
            entity.BenB = formData.GetValueOrDefault("BenB", entity.BenB);
            entity.LoaiNDA = formData.GetValueOrDefault("LoaiNDA", entity.LoaiNDA);
            entity.ThoiHanBaoMat = formData.GetValueOrDefault("ThoiHanBaoMat", entity.ThoiHanBaoMat);
            entity.XacNhanKySo = formData.GetValueOrDefault("XacNhanKySo");
            
            if (formData.ContainsKey("DaDongY") && bool.TryParse(formData["DaDongY"], out bool daDongY))
            {
                entity.DaDongY = daDongY;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update RFQ data
        private async Task<bool> UpdateRFQData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.RFQRequests.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            entity.MaRFQ = formData.GetValueOrDefault("MaRFQ", entity.MaRFQ);
            entity.YeuCauKyThuat = formData.GetValueOrDefault("YeuCauKyThuat", entity.YeuCauKyThuat);
            entity.TieuChuanNghiemThu = formData.GetValueOrDefault("TieuChuanNghiemThu");
            
            if (formData.ContainsKey("HanChotNopHoSo") && DateTime.TryParse(formData["HanChotNopHoSo"], out DateTime hanChot))
            {
                entity.HanChotNopHoSo = hanChot;
            }
            
            if (formData.ContainsKey("DaGuiNhaCungUng") && bool.TryParse(formData["DaGuiNhaCungUng"], out bool daGui))
            {
                entity.DaGuiNhaCungUng = daGui;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Proposal data
        private async Task<bool> UpdateProposalData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.ProposalSubmissions.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            // Only update editable fields (not file paths)
            if (formData.ContainsKey("BaoGiaSoBo") && decimal.TryParse(formData["BaoGiaSoBo"], out decimal baoGia))
            {
                entity.BaoGiaSoBo = baoGia;
            }
            
            entity.ThoiGianTrienKhai = formData.GetValueOrDefault("ThoiGianTrienKhai", entity.ThoiGianTrienKhai);

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Negotiation data
        private async Task<bool> UpdateNegotiationData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.NegotiationForms.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            // Update editable fields (not file path)
            if (formData.ContainsKey("GiaChotCuoiCung") && decimal.TryParse(formData["GiaChotCuoiCung"], out decimal gia))
            {
                entity.GiaChotCuoiCung = gia;
            }
            
            entity.DieuKhoanThanhToan = formData.GetValueOrDefault("DieuKhoanThanhToan", entity.DieuKhoanThanhToan);
            entity.HinhThucKy = formData.GetValueOrDefault("HinhThucKy", entity.HinhThucKy);
            
            if (formData.ContainsKey("DaKySo") && bool.TryParse(formData["DaKySo"], out bool daKy))
            {
                entity.DaKySo = daKy;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update E-Contract data
        private async Task<bool> UpdateEContractData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.EContracts.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;
            // Hợp đồng ký trên eContract MobiFone: trạng thái ký chỉ lấy từ eContract
            if (await _context.ProjectContracts.AnyAsync(c => c.ProjectId == projectId && c.IsActive
                    && c.SigningProvider == Services.EContracts.EContractConstants.ProviderName))
                return false;

            entity.SoHopDong = formData.GetValueOrDefault("SoHopDong", entity.SoHopDong);
            entity.NguoiKyBenA = formData.GetValueOrDefault("NguoiKyBenA", entity.NguoiKyBenA);
            entity.NguoiKyBenB = formData.GetValueOrDefault("NguoiKyBenB", entity.NguoiKyBenB);
            entity.TrangThaiKy = formData.GetValueOrDefault("TrangThaiKy", entity.TrangThaiKy);

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Advance Payment data
        private async Task<bool> UpdateAdvancePaymentData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.AdvancePaymentConfirmations.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            if (formData.ContainsKey("SoTienTamUng") && decimal.TryParse(formData["SoTienTamUng"], out decimal soTien))
            {
                entity.SoTienTamUng = soTien;
            }

            if (formData.ContainsKey("NgayChuyen") && DateTime.TryParse(formData["NgayChuyen"], out DateTime ngay))
            {
                entity.NgayChuyen = ngay;
            }

            if (formData.ContainsKey("DaXacNhanNhanTien") && bool.TryParse(formData["DaXacNhanNhanTien"], out bool daXacNhan))
            {
                entity.DaXacNhanNhanTien = daXacNhan;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Implementation data
        private async Task<bool> UpdateImplementationData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.ImplementationLogs.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            entity.GiaiDoan = formData.GetValueOrDefault("GiaiDoan", entity.GiaiDoan);
            entity.KetQuaThucHien = formData.GetValueOrDefault("KetQuaThucHien", entity.KetQuaThucHien);

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Handover data
        private async Task<bool> UpdateHandoverData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.HandoverReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            entity.DanhMucThietBiJson = formData.GetValueOrDefault("DanhMucThietBiJson", entity.DanhMucThietBiJson);
            entity.DanhMucHoSoJson = formData.GetValueOrDefault("DanhMucHoSoJson", entity.DanhMucHoSoJson);
            entity.NhanXet = formData.GetValueOrDefault("NhanXet", entity.NhanXet);

            if (formData.ContainsKey("DaHoanThanhDaoTao") && bool.TryParse(formData["DaHoanThanhDaoTao"], out bool daHoanThanh))
            {
                entity.DaHoanThanhDaoTao = daHoanThanh;
            }

            if (formData.ContainsKey("DanhGiaSao") && int.TryParse(formData["DanhGiaSao"], out int sao))
            {
                entity.DanhGiaSao = sao;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Acceptance data
        private async Task<bool> UpdateAcceptanceData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.AcceptanceReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            if (formData.ContainsKey("NgayNghiemThu") && DateTime.TryParse(formData["NgayNghiemThu"], out DateTime ngay))
            {
                entity.NgayNghiemThu = ngay;
            }

            entity.ThanhPhanThamGia = formData.GetValueOrDefault("ThanhPhanThamGia", entity.ThanhPhanThamGia);
            entity.KetLuanNghiemThu = formData.GetValueOrDefault("KetLuanNghiemThu", entity.KetLuanNghiemThu);
            entity.VanDeTonDong = formData.GetValueOrDefault("VanDeTonDong", entity.VanDeTonDong);
            entity.ChuKyBenA = formData.GetValueOrDefault("ChuKyBenA", entity.ChuKyBenA);
            entity.ChuKyBenB = formData.GetValueOrDefault("ChuKyBenB", entity.ChuKyBenB);
            entity.TrangThaiKy = formData.GetValueOrDefault("TrangThaiKy", entity.TrangThaiKy);

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }

        // Helper: Update Liquidation data
        private async Task<bool> UpdateLiquidationData(int projectId, Dictionary<string, string> formData, int userId)
        {
            var entity = await _context.LiquidationReports.FirstOrDefaultAsync(x => x.ProjectId == projectId);
            if (entity == null) return false;

            if (formData.ContainsKey("GiaTriThanhToanConLai") && decimal.TryParse(formData["GiaTriThanhToanConLai"], out decimal giaTri))
            {
                entity.GiaTriThanhToanConLai = giaTri;
            }

            entity.SoHoaDon = formData.GetValueOrDefault("SoHoaDon", entity.SoHoaDon);

            if (formData.ContainsKey("SanDaChuyenTien") && bool.TryParse(formData["SanDaChuyenTien"], out bool daChuyenTien))
            {
                entity.SanDaChuyenTien = daChuyenTien;
            }

            if (formData.ContainsKey("HopDongClosed") && bool.TryParse(formData["HopDongClosed"], out bool closed))
            {
                entity.HopDongClosed = closed;
            }

            entity.NguoiSua = userId;
            entity.NgaySua = DateTime.Now;

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
