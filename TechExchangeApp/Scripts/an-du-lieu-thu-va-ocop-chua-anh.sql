/*
  L01, L02, L14 (phản hồi đào tạo 01/12/2026) – CHẠY LÀ ÁP DỤNG NGAY (không có chế độ xem trước).
  Sao lưu CSDL trước khi chạy.

  1. Tin tìm mua thử (tiêu đề có "VHT", "vận hành thử", "dữ liệu thử" hoặc người tạo vht_*): Xuất bản -> Nháp
  2. Nhà cung ứng thử (tên có "VHT", "vận hành thử", "dữ liệu thử" hoặc người tạo vht_*): tắt kích hoạt
  3. Sản phẩm thử (tên có "VHT", "vận hành thử", "dữ liệu thử"): Xuất bản -> Nháp
  4. Sản phẩm OCOP đang xuất bản chưa có ảnh (cả bản tiếng Anh): Xuất bản -> Trả về
  5. Xóa dòng tra cứu (tìm kiếm) của các sản phẩm, nhà cung ứng ở trên

  Chạy: sqlcmd -S <server> -d <database> -U <user> -P <pwd> -f 65001 -I -b -W -i an-du-lieu-thu-va-ocop-chua-anh.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

PRINT N'CSDL đang chạy: ' + DB_NAME() + N' – lúc ' + CONVERT(NVARCHAR(20), GETDATE(), 120);

DECLARE @YC  TABLE (Id BIGINT PRIMARY KEY);
DECLARE @NCU TABLE (Id INT PRIMARY KEY);
DECLARE @SP  TABLE (Id INT PRIMARY KEY);
DECLARE @OC  TABLE (Id INT PRIMARY KEY);

INSERT INTO @YC SELECT Id FROM dbo.ContentsYeuCau
WHERE StatusId = 3
  AND (LOWER(Title) LIKE N'%vht%' OR LOWER(Title) LIKE N'%vận hành thử%' OR LOWER(Title) LIKE N'%dữ liệu thử%'
       OR LOWER(ISNULL(Creator, N'')) LIKE N'vht[_]%');

INSERT INTO @NCU SELECT CungUngId FROM dbo.NhaCungUng
WHERE IsActivated = 1
  AND (LOWER(FullName) LIKE N'%vht%' OR LOWER(FullName) LIKE N'%vận hành thử%' OR LOWER(FullName) LIKE N'%dữ liệu thử%'
       OR LOWER(ISNULL(CreatedBy, N'')) LIKE N'vht[_]%');

INSERT INTO @SP SELECT ID FROM dbo.SanPhamCNTB
WHERE StatusId = 3
  AND (LOWER(Name) LIKE N'%vht%' OR LOWER(Name) LIKE N'%vận hành thử%' OR LOWER(Name) LIKE N'%dữ liệu thử%');

INSERT INTO @OC SELECT ID FROM dbo.SanPhamCNTB
WHERE ProductType = 4 AND StatusId = 3 AND ISNULL(LTRIM(RTRIM(QuyTrinhHinhAnh)), N'') = N''
  AND ID NOT IN (SELECT Id FROM @SP);

PRINT N'== Sẽ xử lý:';
SELECT N'Tin tìm mua -> Nháp' AS Viec, c.Id, LEFT(c.Title, 80) AS Ten FROM dbo.ContentsYeuCau c JOIN @YC x ON x.Id = c.Id
UNION ALL SELECT N'Nhà cung ứng -> Tắt', n.CungUngId, LEFT(n.FullName, 80) FROM dbo.NhaCungUng n JOIN @NCU x ON x.Id = n.CungUngId
UNION ALL SELECT N'Sản phẩm thử -> Nháp', s.ID, LEFT(s.Name, 80) FROM dbo.SanPhamCNTB s JOIN @SP x ON x.Id = s.ID
UNION ALL SELECT N'OCOP chưa có ảnh -> Trả về', s.ID, LEFT(s.Name, 80) FROM dbo.SanPhamCNTB s JOIN @OC x ON x.Id = s.ID
ORDER BY 1, 2;

BEGIN TRAN;

    UPDATE dbo.ContentsYeuCau SET StatusId = 1, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE Id IN (SELECT Id FROM @YC);
    PRINT N'Tin tìm mua đã chuyển Nháp: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.NhaCungUng SET IsActivated = 0, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE CungUngId IN (SELECT Id FROM @NCU);
    PRINT N'Nhà cung ứng đã tắt: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.SanPhamCNTB SET StatusId = 1, Modified = GETDATE()
    WHERE ID IN (SELECT Id FROM @SP);
    PRINT N'Sản phẩm thử đã chuyển Nháp: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.SanPhamCNTB SET StatusId = 4, Modified = GETDATE()
    WHERE ID IN (SELECT Id FROM @OC);
    PRINT N'OCOP chưa có ảnh đã chuyển Trả về: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE FROM dbo.SearchIndexContents
    WHERE (RefId IN (SELECT Id FROM @SP UNION SELECT Id FROM @OC)
           AND TypeName IN (N'Công nghệ', N'Thiết bị', N'Tài sản trí tuệ', N'OCOP'))
       OR (RefId IN (SELECT Id FROM @NCU) AND TypeName = N'Nhà cung ứng');
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

COMMIT;

PRINT N'== Kiểm tra sau khi chạy (đúng thì cả 4 cột = 0):';
SELECT
    (SELECT COUNT(*) FROM dbo.ContentsYeuCau WHERE StatusId = 3 AND (LOWER(Title) LIKE N'%vht%' OR LOWER(Title) LIKE N'%vận hành thử%')) AS TinThuConXuatBan,
    (SELECT COUNT(*) FROM dbo.NhaCungUng WHERE IsActivated = 1 AND (LOWER(FullName) LIKE N'%vht%' OR LOWER(FullName) LIKE N'%vận hành thử%')) AS NccThuConHien,
    (SELECT COUNT(*) FROM dbo.SanPhamCNTB WHERE StatusId = 3 AND (LOWER(Name) LIKE N'%vht%' OR LOWER(Name) LIKE N'%vận hành thử%')) AS SanPhamThuConXuatBan,
    (SELECT COUNT(*) FROM dbo.SanPhamCNTB WHERE ProductType = 4 AND StatusId = 3 AND ISNULL(LTRIM(RTRIM(QuyTrinhHinhAnh)), N'') = N'') AS OcopKhongAnhConXuatBan;
