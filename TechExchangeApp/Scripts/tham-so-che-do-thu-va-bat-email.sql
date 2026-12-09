/*
  1. Chuyển chế độ thử khi ký từ appsettings.json (ESign:TestMode, Signing:TestMode) sang Tham số hệ thống:
     - ESIGN_TEST_MODE   : true = nhập 6 số bất kỳ đều qua bước OTP. Vận hành thật phải false.
     - SIGNING_TEST_MODE : true = ký hợp đồng không kiểm tra, không chuyển bước hồ sơ. Vận hành thật phải false.
     Script đặt cả hai về false để chạy thật.
  2. Bật NOTIFICATION_ENABLE_EMAIL = true để gửi email thông báo các bước giao dịch.
     Chỉ thông báo tạo sau khi bật mới được gửi; thông báo cũ không gửi lại.
  Chạy lại nhiều lần không sao. Bắt buộc -f 65001:
    sqlcmd -S <server> -d TechExchangeNew -f 65001 -I -b -i Scripts/tham-so-che-do-thu-va-bat-email.sql
*/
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
