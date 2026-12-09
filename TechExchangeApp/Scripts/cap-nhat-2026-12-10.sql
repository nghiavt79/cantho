/*
  Cập nhật CSDL mekongx.vn 10/12/2026 - chạy TRƯỚC khi chép bản mới, chạy lại nhiều lần không sao:
    1. Tạo bảng EmailLogs (nhật ký gửi email)
    2. Bật NOTIFICATION_ENABLE_EMAIL = true; ESIGN_TEST_MODE = false, SIGNING_TEST_MODE = false (chạy thật)
    3. Nhãn OCOP, bỏ chữ RFQ (đã có trong gói 09f)
  sqlcmd -S <server> -d <CSDL> -E -f 65001 -I -b -i sql\cap-nhat-2026-12-10.sql
*/
SET QUOTED_IDENTIFIER ON;
GO

-- ===== add-email-logs.sql =====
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
GO

-- ===== tham-so-che-do-thu-va-bat-email.sql =====
SET NOCOUNT ON;

DECLARE @p TABLE (Name nvarchar(100), Val nvarchar(100), Domain nvarchar(50), Description nvarchar(400));
INSERT INTO @p VALUES
 (N'ESIGN_TEST_MODE',   N'false', N'ESIGN',   N'Chế độ thử OTP khi ký: true = nhập 6 số bất kỳ đều ký được (chỉ dùng trên máy thử). Vận hành thật phải để false'),
 (N'SIGNING_TEST_MODE', N'false', N'SIGNING', N'Chế độ thử ký hợp đồng: true = không kiểm tra trạng thái, không chuyển bước hồ sơ (chỉ dùng trên máy thử). Vận hành thật phải để false'),
 (N'NOTIFICATION_ENABLE_EMAIL', N'true', N'NOTIFICATION', N'');

INSERT INTO dbo.SYS_PARAMETERS (Name, Val, Type, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
SELECT p.Name, p.Val, 3, p.Description, 0, 1, p.Domain, 1, 0
FROM @p p
WHERE NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS s WHERE s.Name = p.Name);

UPDATE dbo.SYS_PARAMETERS
SET Val = N'true', Activated = 1,
    Description = N'Bật gửi email thông báo các bước giao dịch (true/false). Mã OTP, xác thực tài khoản, đặt lại mật khẩu luôn được gửi, không phụ thuộc tham số này'
WHERE Name = N'NOTIFICATION_ENABLE_EMAIL';

UPDATE dbo.SYS_PARAMETERS
SET Val = N'false', Activated = 1
WHERE Name IN (N'ESIGN_TEST_MODE', N'SIGNING_TEST_MODE');

SELECT CAST(Name AS nvarchar(30)) AS Name, CAST(Val AS nvarchar(20)) AS Val, Activated FROM dbo.SYS_PARAMETERS
WHERE Name IN (N'ESIGN_TEST_MODE', N'SIGNING_TEST_MODE', N'NOTIFICATION_ENABLE_EMAIL');
GO

-- ===== doi-nhan-ocop-thong-tin-san-pham.sql =====
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Thông tin sản phẩm', En = N'Product information'
WHERE [Key] = N'ocop.verified';

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] = N'ocop.verified';
GO

-- ===== bo-chu-rfq.sql =====
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Yêu cầu báo giá', En = N'Request for quotation'
WHERE [Key] IN (N'dash.step.3', N'seller.pd.rfq', N'workflow.step.3');
PRINT N'Chuỗi giao diện đã đổi: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

UPDATE dbo.ProjectSteps
SET StepName = N'Yêu cầu báo giá'
WHERE StepName = N'Yêu cầu báo giá (RFQ)';
PRINT N'Tên bước dự án đã đổi: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] IN (N'dash.step.3', N'seller.pd.rfq', N'workflow.step.3');
GO
