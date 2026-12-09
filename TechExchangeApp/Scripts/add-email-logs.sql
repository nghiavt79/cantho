/*
Tạo bảng EmailLogs — nhật ký gửi email, xem tại CMS > Nhật ký gửi email.
Nếu chưa có bảng, ứng dụng vẫn gửi email bình thường nhưng không ghi được nhật ký.
Chạy TRƯỚC khi chép bản mới. An toàn, chạy lại được (idempotent).
Chạy: sqlcmd -S <server> -d TechExchangeNew -f 65001 -i Scripts/add-email-logs.sql
*/
IF OBJECT_ID('dbo.EmailLogs', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.EmailLogs (
        Id         int IDENTITY(1,1) NOT NULL CONSTRAINT PK_EmailLogs PRIMARY KEY,
        CreatedAt  datetime2      NOT NULL,
        Source     nvarchar(100)  NOT NULL,
        ToEmail    nvarchar(500)  NULL,
        Subject    nvarchar(500)  NULL,
        ProjectId  int            NULL,
        Status     int            NOT NULL, -- 1 = máy chủ thư đã nhận, 2 = lỗi, 3 = không gửi (kênh email đang tắt)
        Attempts   int            NOT NULL,
        Reason     nvarchar(500)  NULL,
        Detail     nvarchar(2000) NULL,
        MessageId  nvarchar(255)  NULL,
        DurationMs int            NOT NULL
    );
    CREATE INDEX IX_EmailLogs_CreatedAt ON dbo.EmailLogs (CreatedAt DESC);
    PRINT 'EmailLogs created';
END
ELSE
    PRINT 'EmailLogs already exists';
