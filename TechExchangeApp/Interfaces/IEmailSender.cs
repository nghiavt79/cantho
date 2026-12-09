namespace TechExchangeApp.Interfaces
{
    /// <summary>Đầu mối gửi email duy nhất của hệ thống; mỗi lần gọi đều ghi bảng Log (CMS > Nhật ký).</summary>
    public interface IEmailSender
    {
        /// <summary>Gửi email. Lỗi thì ném EmailSendException (Message viết cho người dùng đọc).</summary>
        /// <param name="source">Chức năng gọi gửi thư, hiện ở nhật ký, ví dụ "OTP ký hợp đồng".</param>
        Task SendAsync(string? to, string subject, string body, string source, bool isHtml = true, int? projectId = null);

        /// <summary>Ghi nhật ký một email không được gửi (ví dụ kênh email đang tắt).</summary>
        Task LogSkippedAsync(string? to, string? subject, string source, string reason, int? projectId = null);
    }

    public class EmailSendException : Exception
    {
        public EmailSendException(string message, Exception? inner = null) : base(message, inner) { }
    }
}
