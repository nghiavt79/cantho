using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;
using TechExchangeApp.Services.EContracts;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    /// <summary>Rẽ nhánh ký: ECONTRACT_ENABLED tắt → giữ LocalSigner; bật → eContract MobiFone.</summary>
    public class EContractSigningServiceTests : IDisposable
    {
        private readonly AppDbContext _db;
        private readonly Mock<IEContractClient> _client = new();
        private readonly Mock<ISignaturePlacementService> _placement = new();
        private readonly Mock<ISystemParameterService> _params = new();
        private readonly Mock<IWorkflowService> _workflow = new();
        private readonly string _root;
        private readonly EContractSigningService _svc;

        public EContractSigningServiceTests()
        {
            _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"econtract-{Guid.NewGuid()}").Options);
            _root = Path.Combine(Path.GetTempPath(), $"econtract-test-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_root);

            var env = new Mock<IWebHostEnvironment>();
            env.SetupGet(e => e.ContentRootPath).Returns(_root);
            env.SetupGet(e => e.WebRootPath).Returns(_root);

            _params.Setup(p => p.GetAsync(ParameterKeys.EContractEnv)).ReturnsAsync("DEV");
            _params.Setup(p => p.GetIntAsync(It.IsAny<string>(), It.IsAny<int>())).ReturnsAsync((string _, int d) => d);
            _placement.Setup(p => p.FindPlacement(It.IsAny<byte[]>(), It.IsAny<EContractSignatureParty>()))
                .Returns(new EContractSignaturePlacement(1, 100, 700, 180, 50));

            _svc = new EContractSigningService(_db, _client.Object, _placement.Object, _params.Object,
                new HashService(), Mock.Of<IContractAuditService>(), _workflow.Object,
                Mock.Of<INotificationQueueService>(), new HtmlToPdfService(NullLogger<HtmlToPdfService>.Instance, env.Object),
                env.Object, NullLogger<EContractSigningService>.Instance);
        }

        public void Dispose()
        {
            _db.Dispose();
            try { Directory.Delete(_root, true); } catch { }
        }

        private void Enable(bool on) =>
            _params.Setup(p => p.GetBoolAsync(ParameterKeys.EContractEnabled, It.IsAny<bool>())).ReturnsAsync(on);

        private ProjectContract SeedContract(string? buyerCard = "079123456789", string? sellerCard = "0312345678")
        {
            _db.Users.AddRange(
                new ApplicationUser { Id = 1, UserName = "buyer", FullName = "Nguyễn Văn Mua", Email = "mua@example.com", Domain = "x", SoDinhDanh = buyerCard },
                new ApplicationUser { Id = 2, UserName = "seller", FullName = "Công ty Bán", Email = "ban@example.com", Domain = "x", AccountTypeId = 2, SoDinhDanh = sellerCard });
            _db.Projects.Add(new Project { Id = 10, ProjectCode = "P10", ProjectName = "Dự án", CreatedBy = 1, SelectedSellerId = 2 });

            var pdfPath = Path.Combine(_root, "upload.pdf");
            File.WriteAllBytes(pdfPath, "%PDF-1.4 test"u8.ToArray());
            var c = new ProjectContract
            {
                Id = 5, ProjectId = 10, VersionNumber = 1, SourceType = 2, Title = "Hợp đồng",
                OriginalFilePath = pdfPath, StatusId = (int)ContractStatus.Draft, IsActive = true
            };
            _db.ProjectContracts.Add(c);
            _db.SaveChanges();
            return c;
        }

        [Fact]
        public async Task Prepare_WhenDisabled_KeepsLocalSignerFlow()
        {
            Enable(false);
            var c = SeedContract();

            var (ok, _) = await _svc.PrepareOnReadyToSignAsync(c);

            ok.Should().BeTrue();
            c.SigningProvider.Should().BeNull();
            EContractSigning.IsEContract(c).Should().BeFalse();
            c.FrozenPdfPath.Should().BeNull();
        }

        [Fact]
        public async Task Prepare_WhenEnabled_FreezesPdfAndSwitchesToEContract()
        {
            Enable(true);
            var c = SeedContract();

            var (ok, _) = await _svc.PrepareOnReadyToSignAsync(c);

            ok.Should().BeTrue();
            EContractSigning.IsEContract(c).Should().BeTrue();
            c.EContractEnv.Should().Be("DEV");
            File.Exists(c.FrozenPdfPath).Should().BeTrue();
            c.FrozenPdfSha256.Should().NotBeNullOrEmpty();
        }

        [Fact]
        public async Task Prepare_AlreadyChosenProvider_IsNotChangedByFlag()
        {
            Enable(true);
            var c = SeedContract();
            c.SigningProvider = "LOCAL";

            await _svc.PrepareOnReadyToSignAsync(c);

            c.SigningProvider.Should().Be("LOCAL");
        }

        [Fact]
        public async Task Publish_MissingProfileCardId_DoesNotCallEContract()
        {
            Enable(true);
            var c = SeedContract(buyerCard: null);
            await _svc.PrepareOnReadyToSignAsync(c);
            c.StatusId = (int)ContractStatus.ReadyToSign;
            await _db.SaveChangesAsync();

            var (ok, message) = await _svc.PublishAsync(c.Id, 1);

            ok.Should().BeFalse();
            message.Should().Contain("Bên B").And.Contain("Hồ sơ tài khoản");
            _client.Verify(x => x.CreateContractAsync(It.IsAny<EContractCreateRequest>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public async Task Publish_CreatesWithProfileCardIdsAndIssues()
        {
            Enable(true);
            var c = SeedContract();
            await _svc.PrepareOnReadyToSignAsync(c);
            c.StatusId = (int)ContractStatus.ReadyToSign;
            await _db.SaveChangesAsync();

            EContractCreateRequest? sent = null;
            _client.Setup(x => x.CreateContractAsync(It.IsAny<EContractCreateRequest>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .Callback((EContractCreateRequest r, byte[] _, string _, CancellationToken _) => sent = r)
                .ReturnsAsync(new EContractDto { Id = 777, Status = 0 });
            _client.Setup(x => x.SearchContractsAsync(It.IsAny<string?>(), null, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EContractPage { TotalPages = 1, Entities = { new EContractDto { Id = 777, Status = 20 } } });

            var (ok, _) = await _svc.PublishAsync(c.Id, 1);

            ok.Should().BeTrue();
            c.EContractId.Should().Be(777);
            c.IntegrationState.Should().Be((int)EContractIntegrationState.Processing);
            c.StatusId.Should().Be((int)ContractStatus.SigningInProgress);
            sent!.Participants.Should().HaveCount(2);
            // Bên A = Bán (ordering 1), Bên B = Mua
            sent.Participants[0].Recipients[0].CardId.Should().Be("0312345678");
            sent.Participants[1].Recipients[0].CardId.Should().Be("079123456789");
            _client.Verify(x => x.IssueContractAsync(777, It.IsAny<CancellationToken>()), Times.Once);
            _workflow.Verify(w => w.CompleteStep(10, 7), Times.Never);
        }

        [Fact]
        public async Task Publish_CreateTimeout_MarksUnknownAndBlocksResend()
        {
            Enable(true);
            var c = SeedContract();
            await _svc.PrepareOnReadyToSignAsync(c);
            c.StatusId = (int)ContractStatus.ReadyToSign;
            await _db.SaveChangesAsync();
            _client.Setup(x => x.CreateContractAsync(It.IsAny<EContractCreateRequest>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()))
                .ThrowsAsync(new EContractException(EContractFailureKind.Unknown, "timeout"));

            (await _svc.PublishAsync(c.Id, 1)).ok.Should().BeFalse();
            c.IntegrationState.Should().Be((int)EContractIntegrationState.Unknown);

            (await _svc.PublishAsync(c.Id, 1)).ok.Should().BeFalse();
            _client.Verify(x => x.CreateContractAsync(It.IsAny<EContractCreateRequest>(), It.IsAny<byte[]>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task Sync_Signed_DownloadsFinalPdfAndCompletesStep7()
        {
            Enable(true);
            var c = SeedContract();
            await _svc.PrepareOnReadyToSignAsync(c);
            c.StatusId = (int)ContractStatus.SigningInProgress;
            c.EContractId = 777;
            c.IntegrationState = (int)EContractIntegrationState.Processing;
            await _db.SaveChangesAsync();

            _client.Setup(x => x.SearchContractsAsync(It.IsAny<string?>(), null, It.IsAny<int>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
                .ReturnsAsync(new EContractPage { TotalPages = 1, Entities = { new EContractDto { Id = 777, Status = 30 } } });
            _client.Setup(x => x.GetDocumentsAsync(777, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<EContractDocumentDto> { new() { Id = 1, Type = 1, Path = "https://x/a.pdf" }, new() { Id = 2, Type = 2, Path = "https://x/final.pdf" } });
            _client.Setup(x => x.DownloadPdfAsync("https://x/final.pdf", It.IsAny<CancellationToken>()))
                .ReturnsAsync("%PDF-1.7 signed"u8.ToArray());

            var (ok, _) = await _svc.SyncAsync(c.Id);

            ok.Should().BeTrue();
            c.StatusId.Should().Be((int)ContractStatus.FullySigned);
            c.IntegrationState.Should().Be((int)EContractIntegrationState.Completed);
            File.Exists(c.SignedFilePath).Should().BeTrue();
            _db.ContractSignatures.Count(s => s.ContractId == c.Id).Should().Be(2);
            _workflow.Verify(w => w.CompleteStep(10, 7), Times.Once);

            // Gọi lại không hoàn thành lần nữa
            await _svc.SyncAsync(c.Id);
            _workflow.Verify(w => w.CompleteStep(10, 7), Times.Once);
        }
    }
}
