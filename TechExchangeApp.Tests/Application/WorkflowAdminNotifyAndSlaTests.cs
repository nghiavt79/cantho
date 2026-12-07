using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Moq;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    public class WorkflowAdminNotifyAndSlaTests
    {
        private static AppDbContext NewDb() => new(new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"notify-{Guid.NewGuid()}").Options);

        private static ISystemParameterService Params(Dictionary<string, string?> values)
        {
            var m = new Mock<ISystemParameterService>();
            m.Setup(p => p.GetAsync(It.IsAny<string>())).ReturnsAsync((string k) => values.GetValueOrDefault(k));
            m.Setup(p => p.GetBoolAsync(It.IsAny<string>(), It.IsAny<bool>()))
                .ReturnsAsync((string k, bool d) => values.TryGetValue(k, out var v) && v != null ? v == "true" || v == "1" : d);
            return m.Object;
        }

        private static NotificationQueueService Queue(AppDbContext db, ISystemParameterService p)
        {
            var store = new Mock<IUserStore<ApplicationUser>>();
            var um = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            um.Setup(x => x.FindByIdAsync(It.IsAny<string>()))
                .ReturnsAsync((string id) => new ApplicationUser { Email = $"u{id}@test.local" });
            return new NotificationQueueService(db, um.Object, p);
        }

        [Fact]
        public async Task Admin_nhan_mot_ban_moi_su_kien_du_gui_ca_ben_mua_ben_ban()
        {
            using var db = NewDb();
            var q = Queue(db, Params(new() { [ParameterKeys.WorkflowAdminEmails] = "a@mekongx.vn; b@mekongx.vn" }));

            await q.QueueAsync(1, 99, "Bước 10: Bàn giao", "nội dung bên mua");
            await q.QueueAsync(2, 99, "Bước 10: Bàn giao", "nội dung bên bán");

            var admin = db.Notifications.Where(n => n.UserId == null).ToList();
            admin.Select(n => n.Target).Should().BeEquivalentTo(new[] { "a@mekongx.vn", "b@mekongx.vn" });
            db.Notifications.Count(n => n.UserId != null).Should().Be(2);
        }

        [Fact]
        public async Task Tham_so_trong_hoac_tin_chat_hoac_khong_thuoc_ho_so_thi_admin_khong_nhan()
        {
            using var db = NewDb();
            await Queue(db, Params(new() { [ParameterKeys.WorkflowAdminEmails] = "" })).QueueAsync(1, 99, "T", "C");

            var q = Queue(db, Params(new() { [ParameterKeys.WorkflowAdminEmails] = "a@mekongx.vn" }));
            await q.QueueAsync(1, 99, "Tin nhắn", "C", NotificationChannel.Email, null, copyToAdmins: false);
            await q.QueueAsync(1, null, "Không hồ sơ", "C");

            db.Notifications.Count(n => n.UserId == null).Should().Be(0);
        }

        [Fact]
        public async Task Sla_tat_hoac_tham_so_sai_thi_khong_co_han()
        {
            var opts = Options.Create(new WorkflowOptions());
            using var db = NewDb();

            var off = new WorkflowSlaService(db, Params(new()
            {
                [ParameterKeys.WorkflowSlaEnabled] = "false",
                [ParameterKeys.WorkflowSlaHours] = "2:48"
            }), opts);
            (await off.GetSlaHoursAsync()).Should().BeEmpty();

            var on = new WorkflowSlaService(db, Params(new()
            {
                [ParameterKeys.WorkflowSlaEnabled] = "true",
                [ParameterKeys.WorkflowSlaHours] = "2:48; 3:120;6:72;abc;15:5;4:0"
            }), opts);
            (await on.GetSlaHoursAsync()).Should().BeEquivalentTo(new Dictionary<int, int> { [2] = 48, [3] = 120, [6] = 72 });
        }
    }
}
