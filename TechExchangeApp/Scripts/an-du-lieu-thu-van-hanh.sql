/*
  L01, L02 (phản hồi đào tạo 01/12/2026): ẩn dữ liệu thử vận hành đang công khai.

  Nhóm A – CHẮC CHẮN là dữ liệu thử (tên có "VHT", "vận hành thử", "dữ liệu thử" hoặc người tạo vht_*):
           ẩn khi @ThucHien = 1.
             - Tin tìm mua (ContentsYeuCau): StatusId 3 (Xuất bản) -> 1 (Nháp)
             - Sản phẩm (SanPhamCNTB):       StatusId 3 -> 1
             - Nhà cung ứng (NhaCungUng):    IsActivated 1 -> 0
             - Xóa dòng tra cứu tương ứng trong SearchIndexContents
  Nhóm B – NGHI là dữ liệu thử (nhà cung ứng "a ă â", "ABC", "test", số 0456789123; tin tìm mua "test"): CHỈ LIỆT KÊ để Trung tâm xác nhận,
           không tự ẩn (vd "QUATEST" là tên đơn vị thật).

  @ThucHien = 0 (mặc định): chỉ liệt kê, không sửa gì.
  @ThucHien = 1: sao lưu vào bảng *_Backup_PhanHoi_<ngàygiờ> rồi ẩn nhóm A trong 1 giao dịch.
  Chạy: sqlcmd -S <server> -d <db> -f 65001 -i an-du-lieu-thu-van-hanh.sql
*/
SET QUOTED_IDENTIFIER ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ThucHien BIT = 0;

DECLARE @YC TABLE (Id BIGINT PRIMARY KEY);
DECLARE @SP TABLE (ID INT PRIMARY KEY);
DECLARE @NCU TABLE (CungUngId INT PRIMARY KEY);

INSERT INTO @YC
SELECT Id FROM dbo.ContentsYeuCau
WHERE StatusId = 3 AND (Title LIKE N'%VHT%' OR Title LIKE N'%vận hành thử%' OR Title LIKE N'%dữ liệu thử%' OR Creator LIKE N'vht[_]%');

INSERT INTO @NCU
SELECT CungUngId FROM dbo.NhaCungUng
WHERE IsActivated = 1 AND (FullName LIKE N'%VHT%' OR FullName LIKE N'%vận hành thử%' OR FullName LIKE N'%dữ liệu thử%' OR CreatedBy LIKE N'vht[_]%');

INSERT INTO @SP
SELECT ID FROM dbo.SanPhamCNTB
WHERE StatusId = 3 AND (Name LIKE N'%VHT%' OR Name LIKE N'%vận hành thử%' OR Name LIKE N'%dữ liệu thử%');

PRINT N'== NHÓM A – sẽ ẩn khi @ThucHien = 1';
SELECT N'Tin tìm mua' AS Loai, c.Id, c.LanguageId, LEFT(c.Title, 90) AS Ten, c.Creator AS NguoiTao
FROM dbo.ContentsYeuCau c JOIN @YC x ON x.Id = c.Id
UNION ALL
SELECT N'Nhà cung ứng', n.CungUngId, n.LanguageId, LEFT(n.FullName, 90), n.CreatedBy
FROM dbo.NhaCungUng n JOIN @NCU x ON x.CungUngId = n.CungUngId
UNION ALL
SELECT N'Sản phẩm', s.ID, s.LanguageId, LEFT(s.Name, 90), NULL
FROM dbo.SanPhamCNTB s JOIN @SP x ON x.ID = s.ID
ORDER BY 1, 2;

PRINT N'== NHÓM B – nghi là dữ liệu thử, Trung tâm xác nhận trước khi ẩn';
SELECT N'Nhà cung ứng' AS Loai, n.CungUngId AS Id, n.LanguageId, LEFT(n.FullName, 90) AS Ten, n.Phone, n.CreatedBy AS NguoiTao
FROM dbo.NhaCungUng n
WHERE n.IsActivated = 1 AND n.CungUngId NOT IN (SELECT CungUngId FROM @NCU)
  AND (n.FullName LIKE N'%a ă â%' OR n.FullName LIKE N'%ABC%' OR n.FullName LIKE N'%test%' OR n.Phone LIKE N'%0456789123%')
UNION ALL
SELECT N'Tin tìm mua', c.Id, c.LanguageId, LEFT(c.Title, 90), NULL, c.Creator
FROM dbo.ContentsYeuCau c
WHERE c.StatusId = 3 AND c.Id NOT IN (SELECT Id FROM @YC) AND c.Title LIKE N'%test%'
UNION ALL
SELECT N'Sản phẩm', s.ID, s.LanguageId, LEFT(s.Name, 90), NULL, NULL
FROM dbo.SanPhamCNTB s
WHERE s.StatusId = 3 AND s.ID NOT IN (SELECT ID FROM @SP) AND s.Name LIKE N'%a ă â%'
ORDER BY 1, 2;

IF @ThucHien = 0
BEGIN
    PRINT N'@ThucHien = 0: chỉ liệt kê, chưa sửa gì.';
    RETURN;
END

DECLARE @Tg NVARCHAR(20) = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
DECLARE @Sql NVARCHAR(MAX);

-- Sao lưu
SELECT * INTO #bYC FROM dbo.ContentsYeuCau WHERE Id IN (SELECT Id FROM @YC);
SELECT * INTO #bNCU FROM dbo.NhaCungUng WHERE CungUngId IN (SELECT CungUngId FROM @NCU);
SELECT * INTO #bSP FROM dbo.SanPhamCNTB WHERE ID IN (SELECT ID FROM @SP);
SELECT * INTO #bIdx FROM dbo.SearchIndexContents
WHERE (RefId IN (SELECT ID FROM @SP) AND TypeName IN (N'Công nghệ', N'Thiết bị', N'Tài sản trí tuệ', N'OCOP'))
   OR (RefId IN (SELECT CungUngId FROM @NCU) AND TypeName = N'Nhà cung ứng');

SET @Sql = N'SELECT * INTO dbo.' + QUOTENAME(N'ContentsYeuCau_Backup_PhanHoi_' + @Tg) + N' FROM #bYC;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'NhaCungUng_Backup_PhanHoi_' + @Tg) + N' FROM #bNCU;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SanPhamCNTB_Backup_PhanHoi_' + @Tg) + N' FROM #bSP;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SearchIndexContents_Backup_PhanHoi_' + @Tg) + N' FROM #bIdx;';
EXEC sp_executesql @Sql;
PRINT N'Đã sao lưu vào các bảng *_Backup_PhanHoi_' + @Tg;

BEGIN TRAN;
    UPDATE dbo.ContentsYeuCau SET StatusId = 1, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE Id IN (SELECT Id FROM @YC);
    PRINT N'Tin tìm mua đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.NhaCungUng SET IsActivated = 0, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE CungUngId IN (SELECT CungUngId FROM @NCU);
    PRINT N'Nhà cung ứng đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.SanPhamCNTB SET StatusId = 1, Modified = GETDATE()
    WHERE ID IN (SELECT ID FROM @SP);
    PRINT N'Sản phẩm đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE i FROM dbo.SearchIndexContents i JOIN #bIdx b ON b.Id = i.Id;
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
COMMIT;
