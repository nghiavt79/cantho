using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.EntityFrameworkCore;
using Moq;
using TechExchangeApp.Controllers;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    /// <summary>H02: luồng đơn đặt mua – chuyển trạng thái, lịch sử, thông báo, khiếu nại / đổi trả.</summary>
    public class OcopOrderFlowTests
    {
        private const int BuyerId = 10, SupplierUserId = 20, SupplierId = 500;

        private static AppDbContext NewDb()
        {
            var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"ocop-{Guid.NewGuid()}").Options);
            db.NhaCungUngs.Add(new NhaCungUng { CungUngId = SupplierId, UserId = SupplierUserId, FullName = "NCC thử" });
            db.SanPhamCNTBs.Add(new SanPhamCNTB { ID = 1, Name = "Trà thử", ProductType = 4, NCUId = SupplierId });
            db.OcopOrderRequests.Add(new OcopOrderRequest
            {
                Id = 1, ProductId = 1, SupplierId = SupplierId, HoTen = "Người mua", DienThoai = "0900000000",
                Email = "b@test.local", DiaChiGiao = "Cần Thơ", SoLuong = 2, StatusId = 1, NguoiTao = BuyerId, NgayTao = DateTime.Now
            });
            db.SaveChanges();
            return db;
        }

        private static OcopOrderController Controller(AppDbContext db, int userId, Mock<INotificationQueueService> queue)
        {
            var store = new Mock<IUserStore<ApplicationUser>>();
            var um = new Mock<UserManager<ApplicationUser>>(store.Object, null!, null!, null!, null!, null!, null!, null!, null!);
            um.Setup(x => x.GetUserId(It.IsAny<ClaimsPrincipal>())).Returns(userId.ToString());
            var http = new DefaultHttpContext();
            return new OcopOrderController(db, um.Object, queue.Object)
            {
                ControllerContext = new ControllerContext { HttpContext = http },
                TempData = new TempDataDictionary(http, Mock.Of<ITempDataProvider>())
            };
        }

        [Fact]
        public async Task Xac_nhan_hoan_tat_khieu_nai_phan_hoi_dong_deu_ghi_lich_su_va_bao_cac_ben()
        {
            using var db = NewDb();
            var queue = new Mock<INotificationQueueService>();
            var supplier = Controller(db, SupplierUserId, queue);
            var buyer = Controller(db, BuyerId, queue);

            await supplier.UpdateStatus(1, OcopOrderLog.DaXacNhan, null, "details");
            await supplier.UpdateStatus(1, OcopOrderLog.HoanTat, null, "details");
            (await db.OcopOrderRequests.FindAsync(1))!.StatusId.Should().Be(OcopOrderLog.HoanTat);

            await buyer.Complain(1, OcopOrderComplaint.LoaiDoiTra, "Hộp bị móp, đề nghị đổi hộp khác");
            var complaint = db.OcopOrderComplaints.Single();
            complaint.Loai.Should().Be(OcopOrderComplaint.LoaiDoiTra);

            await supplier.ReplyComplaint(complaint.Id, "Sẽ đổi hộp mới trong 2 ngày");
            await buyer.CloseComplaint(complaint.Id);
            db.OcopOrderComplaints.Single().TrangThai.Should().Be(OcopOrderComplaint.DaDong);

            db.OcopOrderHistories.Count(h => h.OrderId == 1).Should().Be(5);
            // Người mua được báo khi xác nhận, hoàn tất, khi có phản hồi
            queue.Verify(q => q.QueueAsync(BuyerId, null, It.IsAny<string>(), It.IsAny<string>(), NotificationChannel.Email, It.IsAny<string>(), true), Times.Exactly(3));
            // Admin nhận khiếu nại và phản hồi
            queue.Verify(q => q.QueueToAdminsAsync(null, It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Exactly(2));
        }

        [Fact]
        public async Task Huy_khong_co_ly_do_hoac_nhay_buoc_bi_tu_choi()
        {
            using var db = NewDb();
            var supplier = Controller(db, SupplierUserId, new Mock<INotificationQueueService>());

            await supplier.UpdateStatus(1, OcopOrderLog.DaHuy, "  ", null);
            await supplier.UpdateStatus(1, OcopOrderLog.HoanTat, null, null);
            (await db.OcopOrderRequests.FindAsync(1))!.StatusId.Should().Be(OcopOrderLog.MoiGui);

            await supplier.UpdateStatus(1, OcopOrderLog.DaHuy, "Hết hàng", null);
            (await db.OcopOrderRequests.FindAsync(1))!.StatusId.Should().Be(OcopOrderLog.DaHuy);
            db.OcopOrderHistories.Single().NoiDung.Should().Contain("Hết hàng");
        }

        [Fact]
        public async Task Khong_khieu_nai_duoc_khi_don_moi_gui_va_nguoi_khac_khong_xem_duoc_don()
        {
            using var db = NewDb();
            var queue = new Mock<INotificationQueueService>();
            await Controller(db, BuyerId, queue).Complain(1, 1, "Nội dung khiếu nại đủ dài");
            db.OcopOrderComplaints.Should().BeEmpty();

            var other = await Controller(db, 999, queue).Details(1);
            other.Should().BeOfType<NotFoundResult>();
        }
    }
}
