using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Services;
using TechExchangeApp.ViewModel;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    public class EmailOtpSecurityTests
    {
        private static async Task<AppDbContext> DbAsync()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"otp-{Guid.NewGuid()}").Options);
            db.Users.Add(new ApplicationUser { Id = 9, UserName = "u", Email = "cu@example.com", FullName = "U", Domain = "x", EmailVerified = true });
            db.UserOtps.Add(new UserOtp { UserId = 9, OtpType = 1, OtpCode = "123456", ExpiresAt = DateTime.UtcNow.AddMinutes(10), CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
            return db;
        }

        [Theory]
        [InlineData("moi@example.com", false)]
        [InlineData("CU@example.com", true)] // không đổi email thì mã còn dùng được
        public async Task Ma_gui_ve_email_cu_khong_xac_thuc_duoc_email_moi(string email, bool usable)
        {
            using var db = await DbAsync();
            var account = new AccountService(db, null!, null!, null!, null!, null!);
            await account.UpdateProfileAsync(9, new ProfileVm { FullName = "U", Email = email, AccountTypeId = 1 });

            (await db.Users.FindAsync(9))!.EmailVerified.Should().Be(usable);
            var (ok, _) = await Verify(db, null!).VerifyEmailOtpAsync(9, "123456");
            ok.Should().Be(usable);
        }

        [Fact]
        public async Task Nhat_ky_sms_thu_khong_chua_ma_otp()
        {
            var log = new Mock<ILogger<StubSmsSender>>();
            await new StubSmsSender(log.Object).SendAsync("0900000000", "Mã OTP của bạn trên web mekongx.vn là 654321");
            log.Invocations.SelectMany(i => i.Arguments).Select(a => a?.ToString() ?? "")
                .Should().NotContain(s => s.Contains("654321"));
        }

        private static VerificationService Verify(AppDbContext db, TechExchangeApp.Interfaces.ISmsSender sms)
            => new(db, null!, sms, Mock.Of<ILogger<VerificationService>>(), Options.Create(new TechExchangeApp.Configuration.OtpSettings()));
    }
}
