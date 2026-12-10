using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Services;
using Xunit;

namespace TechExchangeApp.Tests.Application
{
    public class ProjectProgressTests
    {
        [Theory]
        [InlineData(false, (int)ContractStatus.FullySigned, 100, 7)]      // không cần NDA: 5/5
        [InlineData(false, (int)ContractStatus.ReadyToSign, 80, 7)]       // chờ ký: 4/5
        [InlineData(true, (int)ContractStatus.FullySigned, 83, 2)]        // cần NDA mà chưa ký: 5/6
        public async Task Danh_sach_ho_so_tinh_tien_do_nhu_trang_chi_tiet(bool needNda, int contract, int percent, int current)
        {
            using var db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase($"progress-{Guid.NewGuid()}").Options);
            db.Projects.Add(new Project { Id = 1, ProjectCode = "P", ProjectName = "P", StatusId = 1, CreatedBy = 9, SelectedSellerId = 8 });
            db.ProjectMembers.Add(new ProjectMember { ProjectId = 1, UserId = 9, Role = 1, IsActive = true });
            db.SanPhamCNTBs.Add(new SanPhamCNTB { ID = 5, Name = "SP", RequiresNDA = needNda });
            db.TechTransferRequests.Add(new TechTransferRequest { ProjectId = 1, FromId = 5, TypeData = 1, StatusId = 1, HoTen = "A", DienThoai = "0", Email = "a@b.c", TenCongNghe = "T", MoTaNhuCau = "M" });
            db.RFQRequests.Add(new RFQRequest { ProjectId = 1, StatusId = 2, MaRFQ = "R", YeuCauKyThuat = "y", TieuChuanNghiemThu = "t" });
            db.ProjectContracts.Add(new ProjectContract { ProjectId = 1, VersionNumber = 1, IsActive = true, StatusId = contract, Title = "HD" });
            await db.SaveChangesAsync();

            var item = (await new ProjectService(db, Options.Create(new WorkflowOptions { VisibleStepCount = 7 })).GetMyProjectsAsync(9)).Single();
            (item.ProgressPercent, item.CurrentStep, item.IsCompleted).Should().Be((percent, current, percent == 100));
        }
    }
}
