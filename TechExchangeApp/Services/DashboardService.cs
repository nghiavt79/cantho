using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Service implementation for dashboard operations.
    /// </summary>
    public class DashboardService : IDashboardService
    {
        private readonly AppDbContext _context;
        private const int MergedNegotiationStep = 5;
        private const int LegalReviewStep = 6;
        private readonly TechExchangeApp.Configuration.WorkflowOptions _workflowOptions;

        public DashboardService(AppDbContext context,
            Microsoft.Extensions.Options.IOptions<TechExchangeApp.Configuration.WorkflowOptions> workflowOptions)
        {
            _context = context;
            _workflowOptions = workflowOptions.Value;
        }

        public async Task<UserDashboardVm> GetDashboardForUserAsync(string userId)
        {
            if (!int.TryParse(userId, out int userIdInt))
            {
                throw new ArgumentException("Invalid user ID format", nameof(userId));
            }

            var user = await _context.Users
                .Where(u => u.Id == userIdInt)
                .Select(u => new { u.FullName, u.UserName })
                .FirstOrDefaultAsync();

            if (user == null)
            {
                throw new InvalidOperationException($"User with ID {userId} not found");
            }

            var userProjectIds = await _context.ProjectMembers
                .Where(pm => pm.UserId == userIdInt && pm.IsActive)
                .Select(pm => pm.ProjectId)
                .ToListAsync();

            if (!userProjectIds.Any())
            {
                return new UserDashboardVm
                {
                    FullName = user.FullName ?? user.UserName ?? string.Empty,
                    UserName = user.UserName ?? string.Empty,
                    TotalProjects = 0,
                    InProgressProjects = 0,
                    WaitingForMe = 0,
                    CompletedProjects = 0,
                    Projects = new List<ProjectDashboardItemVm>()
                };
            }

            var projects = await _context.Projects
                .Where(p => userProjectIds.Contains(p.Id))
                .Select(p => new
                {
                    p.Id,
                    p.ProjectCode,
                    p.ProjectName
                })
                .ToListAsync();

            var projectMembers = await _context.ProjectMembers
                .Where(pm => userProjectIds.Contains(pm.ProjectId) && pm.UserId == userIdInt)
                .Select(pm => new
                {
                    pm.ProjectId,
                    pm.Role
                })
                .ToListAsync();

            var projectItems = new List<ProjectDashboardItemVm>();

            foreach (var project in projects)
            {
                var member = projectMembers.FirstOrDefault(pm => pm.ProjectId == project.Id);

                // Tính như thanh tiến trình trong trang chi tiết hồ sơ (_ProjectStepsNav):
                // trạng thái lấy từ dữ liệu từng bước, bỏ ô NDA khi hồ sơ không cần NDA,
                // bước 5 và 6 gộp một ô, đếm theo số ô đang hiển thị.
                var statuses = await ProjectStepStatusReader.GetStatusesAsync(_context, project.Id);
                var requiresNda = await ProjectStepStatusReader.GetRequiresNdaAsync(_context, project.Id);
                int Status(int stepNumber) => statuses[ProjectStepStatusReader.StepKeys[stepNumber - 1]];
                bool IsCompleted(int stepNumber) => stepNumber == MergedNegotiationStep && _workflowOptions.IsStepVisible(LegalReviewStep)
                    ? Status(MergedNegotiationStep) > 0 && Status(LegalReviewStep) > 0
                    : Status(stepNumber) > 0;

                var visibleSteps = Enumerable.Range(1, ProjectStepStatusReader.StepKeys.Length)
                    .Where(n => _workflowOptions.IsStepVisible(n) && n != LegalReviewStep && !(n == 2 && !requiresNda))
                    .ToList();
                var completedSteps = visibleSteps.Count(IsCompleted);
                var totalDisplaySteps = visibleSteps.Count;
                var isComplete = totalDisplaySteps > 0 && completedSteps == totalDisplaySteps;
                var currentStepNumber = visibleSteps.FirstOrDefault(n => !IsCompleted(n));
                if (currentStepNumber == 0) currentStepNumber = visibleSteps.LastOrDefault(1);

                var progressPercent = totalDisplaySteps > 0
                    ? (int)Math.Round((completedSteps / (double)totalDisplaySteps) * 100)
                    : 0;

                var stepsSummary = visibleSteps
                    .Select(n => new StepMiniVm
                    {
                        StepNumber = n,
                        StatusId = IsCompleted(n) ? 2 : (n == currentStepNumber ? 1 : 0)
                    })
                    .ToList();

                string roleName = member?.Role switch
                {
                    (int)ProjectRole.Buyer => "Buyer",
                    (int)ProjectRole.Seller => "Seller",
                    (int)ProjectRole.Consultant => "Consultant",
                    _ => "Unknown"
                };

                projectItems.Add(new ProjectDashboardItemVm
                {
                    ProjectId = project.Id,
                    Code = project.ProjectCode,
                    Name = project.ProjectName,
                    RoleName = roleName,
                    CurrentStepNumber = currentStepNumber,
                    CurrentStepName = currentStepNumber == MergedNegotiationStep ? "dash.step.5" : $"workflow.step.{currentStepNumber}", // key tên bước (UiTranslations)
                    CurrentStepStatus = isComplete ? "Completed" : "InProgress",
                    CompletedSteps = completedSteps,
                    TotalDisplaySteps = totalDisplaySteps,
                    ProgressPercent = progressPercent,
                    StepsSummary = stepsSummary
                });
            }

            int totalProjects = projectItems.Count;
            int inProgressProjects = projectItems.Count(p =>
                p.StepsSummary.Any(s => s.StatusId == 1) ||
                (p.StepsSummary.Any(s => s.StatusId == 2) && p.StepsSummary.Any(s => s.StatusId == 0)));
            int completedProjects = projectItems.Count(p =>
                p.StepsSummary.Any() && p.StepsSummary.All(s => s.StatusId == 2));
            int waitingForMe = inProgressProjects;

            return new UserDashboardVm
            {
                FullName = user.FullName ?? user.UserName ?? string.Empty,
                UserName = user.UserName ?? string.Empty,
                TotalProjects = totalProjects,
                InProgressProjects = inProgressProjects,
                WaitingForMe = waitingForMe,
                CompletedProjects = completedProjects,
                Projects = projectItems
            };
        }
    }
}
