/*
  L14 (phản hồi đào tạo 01/12/2026): sản phẩm OCOP thiếu ảnh hiện "NO IMAGE".
  Tạm ẩn: sản phẩm OCOP đang Xuất bản (StatusId 3) mà chưa có ảnh (QuyTrinhHinhAnh trống)
  -> chuyển sang Trả về (StatusId 4), cả bản tiếng Việt và tiếng Anh; xóa dòng tra cứu tương ứng.
  Khi bổ sung ảnh thật (được chủ thể đồng ý) thì xuất bản lại trong CMS.

  @ThucHien = 0 (mặc định): chỉ liệt kê.
  @ThucHien = 1: sao lưu vào SanPhamCNTB_Backup_OcopAnh_<ngàygiờ>, SearchIndexContents_Backup_OcopAnh_<ngàygiờ>
                 rồi chuyển trạng thái trong 1 giao dịch.
  Chạy: sqlcmd -S <server> -d <db> -f 65001 -I -i tra-ve-ocop-chua-co-anh.sql
*/
SET QUOTED_IDENTIFIER ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ThucHien BIT = 0;

DECLARE @SP TABLE (ID INT PRIMARY KEY);
INSERT INTO @SP
SELECT ID FROM dbo.SanPhamCNTB
WHERE ProductType = 4 AND StatusId = 3 AND ISNULL(LTRIM(RTRIM(QuyTrinhHinhAnh)), N'') = N'';

PRINT N'== Sản phẩm OCOP đang xuất bản chưa có ảnh';
SELECT s.ID, s.LanguageId, s.Name AS Ten, s.HoTen AS DonViSanXuat
FROM dbo.SanPhamCNTB s JOIN @SP x ON x.ID = s.ID
ORDER BY s.LanguageId, s.ID;

IF @ThucHien = 0
BEGIN
    PRINT N'@ThucHien = 0: chỉ liệt kê, chưa sửa gì.';
    RETURN;
END

DECLARE @Tg NVARCHAR(20) = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
DECLARE @Sql NVARCHAR(MAX);
SELECT * INTO #bSP FROM dbo.SanPhamCNTB WHERE ID IN (SELECT ID FROM @SP);
SELECT * INTO #bIdx FROM dbo.SearchIndexContents WHERE RefId IN (SELECT ID FROM @SP) AND TypeName = N'OCOP';
SET @Sql = N'SELECT * INTO dbo.' + QUOTENAME(N'SanPhamCNTB_Backup_OcopAnh_' + @Tg) + N' FROM #bSP;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SearchIndexContents_Backup_OcopAnh_' + @Tg) + N' FROM #bIdx;';
EXEC sp_executesql @Sql;
PRINT N'Đã sao lưu vào các bảng *_Backup_OcopAnh_' + @Tg;

BEGIN TRAN;
    UPDATE dbo.SanPhamCNTB SET StatusId = 4, Modified = GETDATE()
    WHERE ID IN (SELECT ID FROM @SP);
    PRINT N'Sản phẩm OCOP đã chuyển Trả về: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE i FROM dbo.SearchIndexContents i JOIN #bIdx b ON b.Id = i.Id;
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
COMMIT;
