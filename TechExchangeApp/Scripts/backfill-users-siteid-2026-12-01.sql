/*
Gán SiteId = 1 cho tài khoản đăng ký từ website mekongx.vn bị trống SiteId
(trước bản sửa 01/12/2026, Register/RegisterAjax không gán SiteId nên tài khoản không hiện trong CMS > Quản lý người dùng).
Chỉ sửa dòng SiteId IS NULL có Domain là mekongx.vn; không đụng dữ liệu khác. Chạy lại được (idempotent).
Chạy: sqlcmd -S <server> -d <database> -U <user> -P <pwd> -f 65001 -b -I -i backfill-users-siteid-2026-12-01.sql
*/
SET NOCOUNT ON;

PRINT N'Tài khoản đang trống SiteId, theo Domain:';
SELECT ISNULL(Domain, N'(trống)') AS Domain, COUNT(*) AS SoTaiKhoan
FROM dbo.Users
WHERE SiteId IS NULL
GROUP BY Domain;

DECLARE @n int;

UPDATE dbo.Users
SET SiteId = 1
OUTPUT inserted.UserId, inserted.UserName, inserted.Created
WHERE SiteId IS NULL
  AND Domain IN (N'mekongx.vn', N'www.mekongx.vn');

SET @n = @@ROWCOUNT;
PRINT N'Đã gán SiteId = 1: ' + CAST(@n AS nvarchar(20)) + N' tài khoản';

PRINT N'Còn trống SiteId (Domain khác, không tự sửa - kiểm tra tay):';
SELECT COUNT(*) AS ConTrong FROM dbo.Users WHERE SiteId IS NULL;
