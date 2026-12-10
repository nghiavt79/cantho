using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Helpers;
using TechExchangeApp.Interfaces;
using TechExchangeApp.ViewModel;

namespace TechExchangeApp.Services
{
    public class AccountService : IAccountService
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;
        private readonly IWebHostEnvironment _environment;
        private readonly IProjectService _projectService;
        private readonly Microsoft.Extensions.Caching.Memory.IMemoryCache _cache;

        public AccountService(
            AppDbContext context,
            UserManager<ApplicationUser> userManager,
            IPasswordHasher<ApplicationUser> passwordHasher,
            IWebHostEnvironment environment,
            IProjectService projectService,
            Microsoft.Extensions.Caching.Memory.IMemoryCache cache)
        {
            _context = context;
            _userManager = userManager;
            _passwordHasher = passwordHasher;
            _environment = environment;
            _projectService = projectService;
            _cache = cache;
        }

        public async Task<ProfileVm?> GetProfileAsync(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return null;

            var docs = await _context.UserVerificationDocs
                .Where(d => d.UserId == userId)
                .OrderBy(d => d.DocType)
                .Select(d => new VerifyDocVm
                {
                    Id           = d.Id,
                    DocType      = d.DocType,
                    FileName     = d.FileName,
                    FilePath     = d.FilePath,
                    UploadedAt   = d.UploadedAt,
                    ReviewStatus = d.ReviewStatus
                }).ToListAsync();

            return new ProfileVm
            {
                UserName          = user.UserName ?? "",
                FullName          = user.FullName,
                Email             = user.Email ?? "",
                PhoneNumber       = user.PhoneNumber,
                AvatarUrl         = string.IsNullOrEmpty(user.Img) ? "/images/default-avatar.png" : user.Img,
                LastLogin         = user.LastLogin,
                Created           = user.Created,
                AccountTypeId     = user.AccountTypeId,
                SoDinhDanh        = user.SoDinhDanh,
                PhoneVerified     = user.PhoneVerified,
                EmailVerified     = user.EmailVerified,
                VerificationLevel = user.VerificationLevel,
                Docs              = docs
            };
        }

        public async Task<bool> UpdateProfileAsync(int userId, ProfileVm model)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            var email = model.Email.Trim();
            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                if (await _context.Users.AnyAsync(u => u.Id != userId && u.Email == email))
                    throw new InvalidOperationException("auth.err.emailExists");
                // Email mới phải xác thực lại
                user.EmailVerified     = false;
                user.VerificationLevel = user.PhoneVerified ? 1 : 0;
                // Mã đã gửi về email cũ không được dùng để xác thực email mới (OtpType 1 = email)
                foreach (var otp in await _context.UserOtps.Where(o => o.UserId == userId && o.OtpType == 1 && !o.IsUsed).ToListAsync())
                    otp.IsUsed = true;
            }

            user.FullName        = model.FullName;
            user.Email           = email;
            user.NormalizedEmail = email.ToUpperInvariant();
            user.AccountTypeId   = model.AccountTypeId;
            user.SoDinhDanh      = string.IsNullOrWhiteSpace(model.SoDinhDanh) ? null : model.SoDinhDanh.Trim();

            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return true;
        }

        public async Task<string?> UploadAvatarAsync(int userId, IFormFile file)
        {
            // Validate image
            if (!ImageHelper.ValidateImage(file, out string errorMessage))
            {
                throw new InvalidOperationException(errorMessage);
            }

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return null;

            // Delete old avatar
            ImageHelper.DeleteOldAvatar(user.Img, _environment);

            // Create upload directory
            var uploadDir = Path.Combine(_environment.WebRootPath, "uploads", "avatars");
            if (!Directory.Exists(uploadDir))
            {
                Directory.CreateDirectory(uploadDir);
            }

            // Generate unique filename
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid()}{extension}";
            var filePath = Path.Combine(uploadDir, fileName);

            // Resize and save
            await ImageHelper.ResizeAndSaveImageAsync(file, filePath, 300, 300);

            // Update user record
            var relativePath = $"/uploads/avatars/{fileName}";
            user.Img = relativePath;
            _context.Users.Update(user);
            await _context.SaveChangesAsync();

            return relativePath;
        }

        public async Task<bool> ChangePasswordAsync(int userId, ChangePasswordVm model)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            // Verify current password
            var verificationResult = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash ?? "", model.CurrentPassword);
            if (verificationResult == PasswordVerificationResult.Failed)
            {
                throw new InvalidOperationException("changepwd.err.wrongCurrentPassword");
            }

            // Hash new password
            user.PasswordHash = _passwordHasher.HashPassword(user, model.NewPassword);
            user.SessionVersion++; // vô hiệu mọi cookie đăng nhập cũ (pentest 10/2026)
            
            _context.Users.Update(user);
            await _context.SaveChangesAsync();
            AccountLockGuard.Invalidate(_cache, userId);

            return true;
        }

        public async Task<bool> SetPasswordAsync(int userId, string newPassword)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            // Reuse the same hasher as ChangePasswordAsync
            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
            user.SessionVersion++; // vô hiệu mọi cookie đăng nhập cũ (pentest 10/2026)

            _context.Users.Update(user);
            await _context.SaveChangesAsync();
            AccountLockGuard.Invalidate(_cache, userId);

            return true;
        }

        public Task SetPasswordHashBeforeInsert(ApplicationUser user, string password)
        {
            user.PasswordHash = _passwordHasher.HashPassword(user, password);
            return Task.CompletedTask;
        }

        public async Task<AccountSidebarVm?> GetSidebarDataAsync(int userId)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return null;

            var projectCount = await _projectService.GetProjectCountAsync(userId);

            // Check if user is a seller
            var isSeller = await _context.NhaCungUngs.AnyAsync(n => n.UserId == userId);

            // Count pending invitations for sellers
            var invitationCount = 0;
            var pendingOcopOrderCount = 0;
            if (isSeller)
            {
                invitationCount = await _context.RFQInvitations
                    .Where(i => i.SellerId == userId &&
                               i.IsActive &&
                               i.StatusId != 4 && // Not Declined
                               i.StatusId != 5)   // Not Expired
                    .CountAsync();

                var supplierId = await _context.NhaCungUngs
                    .Where(n => n.UserId == userId)
                    .Select(n => (int?)n.CungUngId)
                    .FirstOrDefaultAsync();
                if (supplierId.HasValue)
                {
                    pendingOcopOrderCount = await _context.OcopOrderRequests
                        .CountAsync(o => o.SupplierId == supplierId.Value && o.StatusId == 1);
                }
            }

            var ocopOrderCount = await _context.OcopOrderRequests.CountAsync(o => o.NguoiTao == userId);

            return new AccountSidebarVm
            {
                FullName = user.FullName ?? user.UserName ?? "User",
                Email = user.Email ?? "",
                AvatarUrl = string.IsNullOrEmpty(user.Img) ? "/images/default-avatar.png" : user.Img,
                ProjectCount = projectCount,
                InvitationCount = invitationCount,
                IsSeller = isSeller,
                OcopOrderCount = ocopOrderCount,
                PendingOcopOrderCount = pendingOcopOrderCount
            };
        }
    }
}
