using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Interfaces;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Services
{
    public class ProjectService : IProjectService
    {
        private readonly AppDbContext _context;
        private readonly TechExchangeApp.Configuration.WorkflowOptions _workflowOptions;

        public ProjectService(AppDbContext context,
            Microsoft.Extensions.Options.IOptions<TechExchangeApp.Configuration.WorkflowOptions> workflowOptions)
        {
            _context = context;
            _workflowOptions = workflowOptions.Value;
        }

        public async Task<List<MyProjectVm>> GetMyProjectsAsync(int userId)
        {
            var projects = await _context.ProjectMembers
                .Where(pm => pm.UserId == userId && pm.IsActive)
                .Include(pm => pm.Project)
                .Select(pm => new
                {
                    pm.Project.Id,
                    pm.Project.ProjectCode,
                    pm.Project.ProjectName,
                    pm.Role,
                    pm.Project.StatusId,
                    pm.Project.CreatedDate
                })
                .ToListAsync();

            var result = new List<MyProjectVm>();

            foreach (var p in projects)
            {
                // Cùng cách tính với Tổng quan và trang chi tiết hồ sơ
                var progress = await ProjectStepStatusReader.GetProgressAsync(_context, _workflowOptions, p.Id);

                result.Add(new MyProjectVm
                {
                    Id = p.Id,
                    Code = p.ProjectCode,
                    Name = p.ProjectName,
                    RoleId = p.Role,
                    Role = GetRoleName(p.Role),
                    CurrentStep = progress.CurrentStep,
                    StatusId = p.StatusId,
                    Status = GetStatusName(p.StatusId),
                    ProgressPercent = progress.Percent,
                    TotalDisplaySteps = progress.VisibleSteps.Count,
                    CreatedDate = p.CreatedDate
                });
            }

            return result.OrderByDescending(p => p.CreatedDate).ToList();
        }

        public async Task<int> GetProjectCountAsync(int userId)
        {
            return await _context.ProjectMembers
                .Where(pm => pm.UserId == userId && pm.IsActive)
                .CountAsync();
        }

        private string GetRoleName(int roleId)
        {
            return roleId switch
            {
                1 => "Buyer",
                2 => "Seller",
                3 => "Consultant",
                _ => "Unknown"
            };
        }

        private string GetStatusName(int statusId)
        {
            return statusId switch
            {
                1 => "Draft",
                2 => "Active",
                3 => "Completed",
                4 => "Cancelled",
                _ => "Unknown"
            };
        }
    }
}
