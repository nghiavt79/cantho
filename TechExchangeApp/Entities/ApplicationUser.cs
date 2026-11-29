using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace TechExchangeApp.Entities
{
    [Table("Users")]
    public class ApplicationUser : IdentityUser<int>
    {


    
        // IdentityUser<int> already has Id, UserName, PasswordHash, Email, PhoneNumber, etc.
        // We need to map these to the existing table columns in OnModelCreating or here if possible.

        // Mapped to "UserId" in DbContext
        // public override int Id { get; set; } 

        [NotMapped]
        public override string SecurityStamp { get; set; } = "legacy-security-stamp";

        // Existing columns from User.cs
        
        public DateTime? LastLogin { get; set; }

        public string? FullName { get; set; }

        public byte IsUser { get; set; }

        public DateTime? Created { get; set; }

        public bool? IsActivated { get; set; }

        public bool? IsShowHome { get; set; }

        public int? Gender { get; set; }

        public string? Phone { get; set; }


        public DateTime? DateOfBirth { get; set; }


        public int? UserTypeId { get; set; }

        public bool? IsAdmin { get; set; }

        public int? TinhTP { get; set; }

        public string? DiaChi { get; set; }

        public string? MobileOrther { get; set; }

        public int? ThoiHan { get; set; }

        public int? TongPhi { get; set; }

        public int? Vip { get; set; }

        public DateTime? bActiveVip { get; set; }

        public string? Code { get; set; }

        public bool? ApproveVip { get; set; }

        public DateTime? DatePost { get; set; }

        public DateTime? DateUp { get; set; }

        public int? NumberPost { get; set; }

        public int? NumberUp { get; set; }

        [Required]
        public string Domain { get; set; } = null!;

        public string? Img { get; set; }

        public int? LanguageId { get; set; }

        public int? ParentId { get; set; }

        public int? SiteId { get; set; }

        // ── Verification fields ──
        public bool PhoneVerified { get; set; } = false;
        public bool EmailVerified { get; set; } = false;
        /// <summary>1 = Cá nhân, 2 = Doanh nghiệp</summary>
        public int AccountTypeId { get; set; } = 1;
        /// <summary>0=None, 1=Phone, 2=Email, 3=Full (docs uploaded)</summary>
        public int VerificationLevel { get; set; } = 0;

        // ── Khóa tài khoản (A.5.1) — không dùng LockoutEnd của Identity vì cột đó bị Ignore ──
        public bool IsLocked { get; set; } = false;
        public string? LockedReason { get; set; }
        public DateTime? LockedAt { get; set; }
        public int? LockedBy { get; set; }

        // ── Số phiên: tăng khi đăng xuất / đổi mật khẩu để vô hiệu cookie cũ (pentest 10/2026) ──
        public int SessionVersion { get; set; } = 0;

        // ── Đồng ý xử lý dữ liệu cá nhân khi đăng ký (HSMT 2.11) ──
        public DateTime? ConsentAt { get; set; }
        public string? ConsentVersion { get; set; }

        // ── Số định danh người ký: MST (doanh nghiệp) hoặc CCCD (cá nhân), khớp chứng thư số khi ký eContract ──
        [System.ComponentModel.DataAnnotations.StringLength(20)]
        public string? SoDinhDanh { get; set; }
    }
}
