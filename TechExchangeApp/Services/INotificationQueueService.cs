using TechExchangeApp.Enums;

namespace TechExchangeApp.Services
{
    /// <summary>
    /// Queues a Notification record (Status=Pending) so the background
    /// NotificationProcessor picks it up and sends email / SMS / SignalR push.
    /// </summary>
    public interface INotificationQueueService
    {
        /// <summary>Queue for int userId.</summary>
        Task QueueAsync(
            int userId,
            int? projectId,
            string title,
            string content,
            NotificationChannel channel = NotificationChannel.Email,
            string? url = null,
            bool copyToAdmins = true);

        /// <summary>Queue for string userId (Identity).</summary>
        Task QueueAsync(
            string userId,
            int? projectId,
            string title,
            string content,
            NotificationChannel channel = NotificationChannel.Email,
            string? url = null,
            bool copyToAdmins = true);

        /// <summary>Gửi email cho danh sách admin (tham số WORKFLOW_ADMIN_EMAILS); trả về số email đã đưa vào hàng đợi.</summary>
        Task<int> QueueToAdminsAsync(int? projectId, string title, string content, string? url = null);
    }
}
