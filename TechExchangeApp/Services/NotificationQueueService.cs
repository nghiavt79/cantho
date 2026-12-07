using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TechExchangeApp.Configuration;
using TechExchangeApp.Data;
using TechExchangeApp.Entities;
using TechExchangeApp.Enums;
using TechExchangeApp.Interfaces;

namespace TechExchangeApp.Services
{
    public class NotificationQueueService : INotificationQueueService
    {
        private readonly AppDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ISystemParameterService _params;

        // Mỗi sự kiện thường gửi riêng cho bên mua và bên bán: admin chỉ nhận một bản trong khoảng này
        private static readonly TimeSpan AdminCopyDedupWindow = TimeSpan.FromMinutes(5);

        public NotificationQueueService(AppDbContext context, UserManager<ApplicationUser> userManager,
            ISystemParameterService @params)
        {
            _context = context;
            _userManager = userManager;
            _params = @params;
        }

        public async Task QueueAsync(
            int userId,
            int? projectId,
            string title,
            string content,
            NotificationChannel channel = NotificationChannel.Email,
            string? url = null,
            bool copyToAdmins = true)
        {
            await QueueAsync(userId.ToString(), projectId, title, content, channel, url, copyToAdmins);
        }

        public async Task QueueAsync(
            string userId,
            int? projectId,
            string title,
            string content,
            NotificationChannel channel = NotificationChannel.Email,
            string? url = null,
            bool copyToAdmins = true)
        {
            // Resolve email/phone as Target
            string? target = null;
            var user = await _userManager.FindByIdAsync(userId);
            if (user != null)
            {
                target = channel == NotificationChannel.Sms
                    ? user.PhoneNumber
                    : user.Email;
            }

            var notification = new Notification
            {
                UserId      = userId,
                Target      = target,
                Title       = title,
                Content     = content,
                ProjectId   = projectId,
                Channel     = (int)channel,
                Status      = (int)NotificationStatus.Pending,
                CreatedDate = DateTime.UtcNow,
                Url         = url
            };

            _context.Notifications.Add(notification);
            await _context.SaveChangesAsync();

            if (copyToAdmins && projectId.HasValue && channel == NotificationChannel.Email)
                await QueueAdminCopiesAsync(projectId.Value, title, content, url);
        }

        public async Task<int> QueueToAdminsAsync(int? projectId, string title, string content, string? url = null)
        {
            var emails = await GetAdminEmailsAsync();
            foreach (var email in emails)
                _context.Notifications.Add(NewAdminNotification(email, projectId, title, content, url));
            if (emails.Count > 0) await _context.SaveChangesAsync();
            return emails.Count;
        }

        /// <summary>
        /// Bản sao thông báo bước giao dịch cho danh sách email admin (tham số WORKFLOW_ADMIN_EMAILS).
        /// Bỏ qua nếu admin vừa nhận thông báo cùng hồ sơ, cùng tiêu đề trong AdminCopyDedupWindow.
        /// </summary>
        private async Task QueueAdminCopiesAsync(int projectId, string title, string content, string? url)
        {
            try
            {
                var emails = await GetAdminEmailsAsync();
                if (emails.Count == 0) return;

                var since = DateTime.UtcNow - AdminCopyDedupWindow;
                var already = await _context.Notifications.AsNoTracking()
                    .Where(n => n.UserId == null && n.ProjectId == projectId && n.Title == title && n.CreatedDate >= since)
                    .Select(n => n.Target)
                    .ToListAsync();
                var sent = new HashSet<string>(already.Where(t => t != null)!, StringComparer.OrdinalIgnoreCase);

                var added = 0;
                foreach (var email in emails.Where(e => !sent.Contains(e)))
                {
                    _context.Notifications.Add(NewAdminNotification(email, projectId, title, content, url));
                    added++;
                }
                if (added > 0) await _context.SaveChangesAsync();
            }
            catch
            {
                // Bản sao cho admin không được làm hỏng thông báo chính
            }
        }

        private async Task<List<string>> GetAdminEmailsAsync()
        {
            var raw = await _params.GetAsync(ParameterKeys.WorkflowAdminEmails);
            if (string.IsNullOrWhiteSpace(raw)) return new();
            return raw.Split(new[] { ';', ',', '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Where(e => e.Contains('@'))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static Notification NewAdminNotification(string email, int? projectId, string title, string content, string? url) => new()
        {
            UserId      = null, // không gắn tài khoản: chỉ gửi email, không hiện ở chuông thông báo
            Target      = email,
            Title       = title,
            Content     = content,
            ProjectId   = projectId,
            Channel     = (int)NotificationChannel.Email,
            Status      = (int)NotificationStatus.Pending,
            CreatedDate = DateTime.UtcNow,
            Url         = url
        };
    }
}
