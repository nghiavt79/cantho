/*
    AD01, AD02 – Dọn dữ liệu sinh ra từ kiểm thử bảo mật (16–19/09/2026 và 05–15/10/2026) và tài khoản thử.
    Chạy: sqlcmd ... -f 65001 -I -b -s "|" -W -i don-du-lieu-kiem-thu-ad01-ad02.sql -o ket-qua.txt

    MẶC ĐỊNH @ThucHien = 0: CHỈ THỐNG KÊ, không sửa gì. Gửi ket-qua.txt để Trung tâm duyệt danh sách.
    Đặt @ThucHien = 1 (sau khi Trung tâm duyệt) thì:
      1. Sao lưu vào bảng *_Backup_AD01_<yyyyMMdd_HHmm> (Feedback, OcopOrderRequests và lịch sử/khiếu nại kèm theo).
      2. Xóa đơn đặt mua và phản hồi tạo trong đợt kiểm thử (16–19/09 và 05–15/10/2026), hoặc có email công cụ quét
         (burpcollaborator, oastify, interact.sh) ở bất kỳ ngày nào.
      3. KHÓA (không xóa) tài khoản thử theo danh sách mẫu tên bên dưới; ghi lý do khóa.
    Chạy lại nhiều lần không sao.
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

DECLARE @ThucHien BIT = 0;
DECLARE @Tu  DATETIME = '2026-10-05';
DECLARE @Den DATETIME = '2026-10-16';   -- hết ngày 15/10
DECLARE @Tu2  DATETIME = '2026-09-16';  -- đợt quét 16–19/09/2026
DECLARE @Den2 DATETIME = '2026-09-20';
DECLARE @Ngay NVARCHAR(20) = FORMAT(GETDATE(), 'yyyyMMdd_HHmm');

-- ===== 1. Đơn đặt mua (AD01) =====
IF OBJECT_ID('tempdb..#Don') IS NOT NULL DROP TABLE #Don;
SELECT Id INTO #Don FROM dbo.OcopOrderRequests
WHERE (NgayTao >= @Tu AND NgayTao < @Den) OR (NgayTao >= @Tu2 AND NgayTao < @Den2)
   OR Email LIKE '%burpcollaborator%' OR Email LIKE '%oastify%' OR Email LIKE '%interact.sh%';

PRINT N'--- AD01: Đơn đặt mua ---';
SELECT N'Tổng đơn' AS Muc, COUNT(*) AS SoLuong FROM dbo.OcopOrderRequests
UNION ALL SELECT N'Đơn thuộc đợt kiểm thử / email công cụ quét', COUNT(*) FROM #Don
UNION ALL SELECT N'Đơn còn lại sau khi dọn', COUNT(*) FROM dbo.OcopOrderRequests WHERE Id NOT IN (SELECT Id FROM #Don);
SELECT FORMAT(NgayTao, 'yyyy-MM') AS Thang, COUNT(*) AS SoDon FROM dbo.OcopOrderRequests GROUP BY FORMAT(NgayTao, 'yyyy-MM') ORDER BY 1;
PRINT N'Mẫu 10 đơn còn lại (để xem có đơn thử nào sót):';
SELECT TOP 10 Id, NgayTao, LEFT(HoTen, 40) AS HoTen, LEFT(Email, 50) AS Email, StatusId
FROM dbo.OcopOrderRequests WHERE Id NOT IN (SELECT Id FROM #Don) ORDER BY NgayTao DESC;

-- ===== 2. Phản hồi (AD01) =====
IF OBJECT_ID('tempdb..#PH') IS NOT NULL DROP TABLE #PH;
SELECT Id INTO #PH FROM dbo.Feedback
WHERE (Created >= @Tu AND Created < @Den) OR (Created >= @Tu2 AND Created < @Den2)
   OR Email LIKE '%burpcollaborator%' OR Email LIKE '%oastify%' OR Email LIKE '%interact.sh%';

PRINT N'--- AD01: Phản hồi ---';
SELECT N'Tổng phản hồi' AS Muc, COUNT(*) AS SoLuong FROM dbo.Feedback
UNION ALL SELECT N'Phản hồi thuộc đợt kiểm thử / email công cụ quét', COUNT(*) FROM #PH
UNION ALL SELECT N'Phản hồi còn lại sau khi dọn', COUNT(*) FROM dbo.Feedback WHERE Id NOT IN (SELECT Id FROM #PH);
SELECT TOP 10 Id, Created, LEFT(FullName, 40) AS HoTen, LEFT(Email, 50) AS Email
FROM dbo.Feedback WHERE Id NOT IN (SELECT Id FROM #PH) ORDER BY Created DESC;

-- ===== 3. Tài khoản thử (AD02) =====
IF OBJECT_ID('tempdb..#TK') IS NOT NULL DROP TABLE #TK;
SELECT UserId INTO #TK FROM dbo.Users
WHERE ISNULL(IsAdmin, 0) = 0
  AND (   UserName LIKE 'nguoimua%' OR UserName LIKE 'nguoiban%'
       OR UserName LIKE 'vht[_]%'   OR UserName LIKE 'ptest[_]%'
       OR UserName LIKE 'test%'     OR UserName LIKE 'zzprobe%'
       OR UserName LIKE '%[''"<>]%' );   -- tên có dấu nháy / ký tự HTML
-- Lưu ý: tài khoản duy_* (đào tạo lần 1) KHÔNG nằm trong danh sách khóa; Trung tâm quyết riêng.

PRINT N'--- AD02: Tài khoản thử sẽ bị khóa ---';
SELECT u.UserId, u.UserName, LEFT(u.FullName, 40) AS HoTen, u.Created, u.IsLocked
FROM dbo.Users u WHERE u.UserId IN (SELECT UserId FROM #TK) ORDER BY u.UserName;
PRINT N'Tài khoản duy_* (chỉ liệt kê, không khóa):';
SELECT UserId, UserName, Created, IsLocked FROM dbo.Users WHERE UserName LIKE 'duy[_]%' ORDER BY UserName;

IF @ThucHien = 0
BEGIN
    PRINT N'@ThucHien = 0: chỉ thống kê, chưa sửa gì.';
    RETURN;
END

-- ===== Thực hiện =====
BEGIN TRAN;

DECLARE @sql NVARCHAR(MAX);
SET @sql = N'SELECT * INTO dbo.OcopOrderRequests_Backup_AD01_' + @Ngay + N' FROM dbo.OcopOrderRequests WHERE Id IN (SELECT Id FROM #Don);
SELECT * INTO dbo.Feedback_Backup_AD01_' + @Ngay + N' FROM dbo.Feedback WHERE Id IN (SELECT Id FROM #PH);';
IF OBJECT_ID('dbo.OcopOrderHistories') IS NOT NULL
    SET @sql += N' SELECT * INTO dbo.OcopOrderHistories_Backup_AD01_' + @Ngay + N' FROM dbo.OcopOrderHistories WHERE OrderId IN (SELECT Id FROM #Don);';
IF OBJECT_ID('dbo.OcopOrderComplaints') IS NOT NULL
    SET @sql += N' SELECT * INTO dbo.OcopOrderComplaints_Backup_AD01_' + @Ngay + N' FROM dbo.OcopOrderComplaints WHERE OrderId IN (SELECT Id FROM #Don);';
IF OBJECT_ID('dbo.OcopOrderRequests_Backup_AD01_' + @Ngay) IS NOT NULL
BEGIN
    ROLLBACK;
    RAISERROR(N'Bảng sao lưu cùng phút đã có, chờ 1 phút rồi chạy lại.', 16, 1);
    RETURN;
END
EXEC sp_executesql @sql;

IF OBJECT_ID('dbo.OcopOrderHistories') IS NOT NULL
    EXEC(N'DELETE FROM dbo.OcopOrderHistories WHERE OrderId IN (SELECT Id FROM #Don);');
IF OBJECT_ID('dbo.OcopOrderComplaints') IS NOT NULL
    EXEC(N'DELETE FROM dbo.OcopOrderComplaints WHERE OrderId IN (SELECT Id FROM #Don);');
DELETE FROM dbo.OcopOrderRequests WHERE Id IN (SELECT Id FROM #Don);
DELETE FROM dbo.Feedback WHERE Id IN (SELECT Id FROM #PH);

UPDATE dbo.Users
SET IsLocked = 1, LockedAt = GETDATE(), LockedReason = N'AD02: tài khoản thử/kiểm thử, khóa trước ra mắt'
WHERE UserId IN (SELECT UserId FROM #TK) AND IsLocked = 0;

COMMIT;

PRINT N'Đã sao lưu, dọn dữ liệu và khóa tài khoản thử. Kết quả sau khi dọn:';
SELECT N'Đơn đặt mua còn lại' AS Muc, COUNT(*) AS SoLuong FROM dbo.OcopOrderRequests
UNION ALL SELECT N'Phản hồi còn lại', COUNT(*) FROM dbo.Feedback
UNION ALL SELECT N'Tài khoản thử đã khóa', COUNT(*) FROM dbo.Users WHERE UserId IN (SELECT UserId FROM #TK) AND IsLocked = 1;
