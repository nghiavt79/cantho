using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;
using TechExchangeApp.Services.EContracts;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    /// <summary>Soạn hợp đồng tự động chọn mẫu theo cách ký (ECONTRACT_ENABLED).</summary>
    public class ContractTemplateSelectionTests
    {
        private static (ContractService svc, AppDbContext db) Create(bool eContractEnabled)
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"tpl-{Guid.NewGuid()}").Options);
            db.Projects.Add(new Project { Id = 7, ProjectCode = "P7", ProjectName = "Dự án mẫu" });
            db.SaveChanges();

            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "TechExchangeApp.sln")))
                dir = dir.Parent;
            var env = new Mock<IWebHostEnvironment>();
            env.SetupGet(e => e.ContentRootPath).Returns(Path.Combine(dir!.FullName, "TechExchangeApp"));
            env.SetupGet(e => e.WebRootPath).Returns(Path.Combine(dir.FullName, "TechExchangeApp", "wwwroot"));

            var eContract = new Mock<IEContractSigningService>();
            eContract.Setup(e => e.IsEnabledAsync()).ReturnsAsync(eContractEnabled);

            var svc = new ContractService(db, new HashService(), Mock.Of<IContractAuditService>(),
                Mock.Of<IContractApprovalService>(), Mock.Of<IWorkflowService>(), env.Object,
                NullLogger<ContractService>.Instance, eContract.Object);
            return (svc, db);
        }

        [Fact]
        public async Task Disabled_UsesLocalSignerTemplate()
        {
            var (svc, db) = Create(false);
            using (db)
            {
                var c = await svc.AutoCreateDraftAsync(7, 1);

                c.HtmlContent.Should().Contain("<strong>04 bản</strong>");
                c.HtmlContent.Should().Contain("(Ký, ghi rõ họ tên, đóng dấu)");
                c.HtmlContent.Should().NotContain("eContract MobiFone");
            }
        }

        [Fact]
        public async Task Enabled_UsesEContractTemplate()
        {
            var (svc, db) = Create(true);
            using (db)
            {
                var c = await svc.AutoCreateDraftAsync(7, 1);

                c.HtmlContent.Should().Contain("hợp đồng điện tử");
                c.HtmlContent.Should().Contain("(Ký, ghi rõ họ tên – ký số trên eContract MobiFone)");
                c.HtmlContent.Should().NotContain("<strong>04 bản</strong>");
                c.HtmlContent.Should().NotContain("{{", "mọi placeholder vẫn được thay như mẫu chung");
            }
        }
    }
}
