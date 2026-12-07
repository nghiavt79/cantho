using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using TechExchangeApp.BackgroundServices;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    /// <summary>H03: che thông tin cá nhân trước khi gửi OpenAI, tự xóa hội thoại AI quá hạn lưu.</summary>
    public class AiChatPrivacyTests
    {
        [Theory]
        [InlineData("Gọi tôi số 0912 345 678 nhé", "Gọi tôi số [số điện thoại] nhé")]
        [InlineData("sdt +84912345678, mail a.b@cantho.gov.vn", "sdt [số điện thoại], mail [email]")]
        [InlineData("Máy sấy 2000 W giá 150000000 đồng", "Máy sấy 2000 W giá 150000000 đồng")]
        public void MaskPersonalInfo_che_dien_thoai_email(string input, string expected)
            => AiChatService.MaskPersonalInfo(input).Should().Be(expected);

        private static (IServiceProvider sp, AppDbContext db) Build(int days)
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"aichat-{Guid.NewGuid()}").Options);
            var p = new Mock<ISystemParameterService>();
            p.Setup(x => x.GetIntAsync(ParameterKeys.AiChatRetentionDays, It.IsAny<int>())).ReturnsAsync(days);
            var sp = new ServiceCollection().AddSingleton(db).AddSingleton(p.Object).BuildServiceProvider();
            return (sp, db);
        }

        private static void Seed(AppDbContext db, DateTime now)
        {
            db.AiChatSessions.AddRange(
                new AiChatSession { Id = 1, SessionKey = "old", CreatedAt = now.AddDays(-100), LastMessageAt = now.AddDays(-95) },
                new AiChatSession { Id = 2, SessionKey = "recent", CreatedAt = now.AddDays(-100), LastMessageAt = now.AddDays(-5) },
                new AiChatSession { Id = 3, SessionKey = "nomsg", CreatedAt = now.AddDays(-120) });
            db.AiChatMessages.AddRange(
                new AiChatMessage { SessionId = 1, Role = "user", Content = "a", CreatedAt = now.AddDays(-95) },
                new AiChatMessage { SessionId = 2, Role = "user", Content = "b", CreatedAt = now.AddDays(-5) });
            db.SaveChanges();
        }

        [Fact]
        public async Task Xoa_phien_qua_han_giu_phien_moi()
        {
            var now = new DateTime(2026, 12, 7, 10, 0, 0);
            var (sp, db) = Build(90);
            Seed(db, now);

            (await AiChatRetentionBackgroundService.RunOnceAsync(sp, now)).Should().Be(2);
            db.AiChatSessions.Select(s => s.SessionKey).Should().BeEquivalentTo(new[] { "recent" });
            db.AiChatMessages.Should().ContainSingle(m => m.SessionId == 2);
        }

        [Fact]
        public async Task Tham_so_0_khong_xoa()
        {
            var now = new DateTime(2026, 12, 7, 10, 0, 0);
            var (sp, db) = Build(0);
            Seed(db, now);

            (await AiChatRetentionBackgroundService.RunOnceAsync(sp, now)).Should().Be(0);
            db.AiChatSessions.Count().Should().Be(3);
        }
    }
}
