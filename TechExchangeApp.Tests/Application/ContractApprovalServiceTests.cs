using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    /// <summary>Hồ sơ không có tư vấn viên chỉ cần bên mua và bên bán duyệt hợp đồng.</summary>
    public class ContractApprovalServiceTests : IDisposable
    {
        private readonly AppDbContext _db = new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"approval-{Guid.NewGuid()}").Options);
        private readonly ContractApprovalService _svc;

        public ContractApprovalServiceTests()
        {
            _svc = new ContractApprovalService(_db, Mock.Of<IContractAuditService>(),
                NullLogger<ContractApprovalService>.Instance);
            _db.ProjectContracts.Add(new ProjectContract
            {
                Id = 5, ProjectId = 10, VersionNumber = 1, Title = "Hợp đồng", IsActive = true,
                StatusId = (int)ContractStatus.WaitingPartyReview
            });
            // Tư vấn viên của hồ sơ khác không được ảnh hưởng hồ sơ này
            _db.ProjectMembers.Add(new ProjectMember { ProjectId = 99, UserId = 9, Role = 3 });
            _db.SaveChanges();
        }

        public void Dispose() => _db.Dispose();

        private void AddConsultant(bool active, bool accountExists = true)
        {
            if (accountExists)
                _db.Users.Add(new ApplicationUser { Id = 3, UserName = "tuvan", FullName = "Tư vấn", Email = "tv@example.com", Domain = "x" });
            _db.ProjectMembers.Add(new ProjectMember { ProjectId = 10, UserId = 3, Role = 3, IsActive = active });
            _db.SaveChanges();
        }

        private async Task Approve(params int[] roles)
        {
            foreach (var r in roles)
                (await _svc.SubmitDecisionAsync(5, r, r, true, null, null, null)).ok.Should().BeTrue();
        }

        [Fact]
        public async Task NoConsultant_BuyerAndSellerAreEnough()
        {
            await Approve(1);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeFalse();
            await Approve(2);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeTrue();
        }

        [Fact]
        public async Task WithConsultant_StillNeedsConsultantApproval()
        {
            AddConsultant(active: true);
            await Approve(1, 2);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeFalse();
            await Approve(3);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeTrue();
        }

        [Fact]
        public async Task ConsultantWithDeletedAccount_IsNotRequired()
        {
            AddConsultant(active: true, accountExists: false);
            await Approve(1, 2);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeTrue();
        }

        [Fact]
        public async Task RemovedConsultant_IsNotRequired()
        {
            AddConsultant(active: false);
            (await _svc.GetRequiredRolesAsync(10)).Should().Equal(1, 2);
            await Approve(1, 2);
            (await _svc.AllPartiesApprovedAsync(5)).Should().BeTrue();
        }
    }
}
