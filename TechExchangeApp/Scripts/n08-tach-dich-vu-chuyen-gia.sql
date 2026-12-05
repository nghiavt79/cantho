/*
  N08: Lưu hồ sơ chuyên gia làm mất mô tả dịch vụ; trang chủ in mã số dịch vụ ("– 28").
  Nguyên nhân: ô NhaTuVan.DichVu vừa chứa mô tả bằng chữ (dữ liệu cũ), vừa chứa mã dịch vụ (CMS ghi khi tích chọn).
  Sửa:
    1. Tạo bảng NhaTuVanDichVu (TuVanId, DichVuId, TenDichVu): lưu cả mã và tên dịch vụ đã chọn.
       TuVanId là bản gốc tiếng Việt; bản tiếng Anh dùng chung qua OriginalId.
    2. Chuyển các mã đang nằm trong ô DichVu sang bảng mới.
    3. Ô DichVu chỉ giữ mô tả bằng chữ: khôi phục mô tả cho chuyên gia đã bị ghi đè bằng mã
       (đối chiếu theo họ tên, nội dung lấy từ hồ sơ gốc); dòng không có mô tả thì để trống.
  Sao lưu: bảng NhaTuVan_DichVu_Backup_20261206 (TuVanId, DichVu cũ) – chỉ tạo ở lần chạy đầu.
  Chạy lại nhiều lần không sao. Phải chạy TRƯỚC khi chép bản ứng dụng mới.

  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -s "|" -W -i n08-tach-dich-vu-chuyen-gia.sql -o ket-qua-n08.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.NhaTuVanDichVu', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.NhaTuVanDichVu (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_NhaTuVanDichVu PRIMARY KEY,
        TuVanId   INT NOT NULL,
        DichVuId  INT NOT NULL,
        TenDichVu NVARCHAR(500) NOT NULL CONSTRAINT DF_NhaTuVanDichVu_Ten DEFAULT (N'')
    );
    CREATE UNIQUE INDEX UX_NhaTuVanDichVu ON dbo.NhaTuVanDichVu (TuVanId, DichVuId);
    CREATE INDEX IX_NhaTuVanDichVu_DichVuId ON dbo.NhaTuVanDichVu (DichVuId, TuVanId);
    PRINT N'Đã tạo bảng NhaTuVanDichVu.';
END
GO

IF OBJECT_ID('dbo.NhaTuVan_DichVu_Backup_20261206', 'U') IS NULL
BEGIN
    SELECT TuVanId, LanguageId, FullName, DichVu, GETDATE() AS BackupAt
    INTO dbo.NhaTuVan_DichVu_Backup_20261206
    FROM dbo.NhaTuVan;
    PRINT N'Đã sao lưu ô DichVu vào NhaTuVan_DichVu_Backup_20261206.';
END
GO

BEGIN TRAN;

/* 2. Mã trong ô DichVu (chỉ gồm chữ số và dấu ;) -> bảng mới, gắn với bản gốc tiếng Việt */
;WITH MaCu AS (
    SELECT COALESCE(n.OriginalId, n.TuVanId) AS RootId, TRY_CAST(LTRIM(RTRIM(s.value)) AS INT) AS DichVuId
    FROM dbo.NhaTuVan n
    CROSS APPLY STRING_SPLIT(n.DichVu, ';') s
    WHERE NULLIF(LTRIM(RTRIM(n.DichVu)), N'') IS NOT NULL
      AND n.DichVu NOT LIKE N'%[^0-9; ]%'
)
INSERT INTO dbo.NhaTuVanDichVu (TuVanId, DichVuId, TenDichVu)
SELECT DISTINCT m.RootId, m.DichVuId, c.Title
FROM MaCu m
JOIN dbo.Category c ON c.CatId = m.DichVuId AND c.ParentId = 2 AND c.LanguageId = 1
WHERE m.DichVuId > 0
  AND NOT EXISTS (SELECT 1 FROM dbo.NhaTuVanDichVu d WHERE d.TuVanId = m.RootId AND d.DichVuId = m.DichVuId);
PRINT N'Số dòng dịch vụ đã chuyển sang bảng mới: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

/* 3. Khôi phục mô tả bằng chữ cho dòng tiếng Việt đang chứa mã số */
DECLARE @MoTa TABLE (FullName NVARCHAR(200) NOT NULL, MoTa NVARCHAR(1000) NOT NULL);
INSERT INTO @MoTa (FullName, MoTa) VALUES
(N'Nhan Minh Trí',          N'Tư vấn công nghệ sau thu hoạch, hóa học thực phẩm, hợp tác nghiên cứu quốc tế (Bỉ, Úc).'),
(N'Nguyễn Văn Mười',        N'Tư vấn công nghệ bảo quản và chế biến thực phẩm, xây dựng quy trình sản xuất cho doanh nghiệp nông sản - thực phẩm.'),
(N'Nguyễn Chí Ngôn',        N'Tư vấn tự động hóa, điều khiển thông minh, IoT, thị giác máy, ứng dụng AI trong nông nghiệp và công nghiệp.'),
(N'Nguyễn Hoài Anh',        N'Tư vấn thiết kế đồ họa - quảng cáo, ứng dụng công nghệ AR/VR trong mỹ thuật ứng dụng và truyền thông.'),
(N'Nguyễn Thị Lang',        N'Tư vấn chọn tạo giống lúa (chống chịu mặn, hạn, ngập, phẩm chất cao), ứng dụng chỉ thị phân tử trong chọn giống cây trồng.'),
(N'Nguyễn Hữu Hiệp',        N'Tư vấn phân lập, tuyển chọn vi sinh vật (cố định đạm, nội sinh, kháng khuẩn) phục vụ nông nghiệp và xử lý môi trường.'),
(N'Trương Minh Nhật Quang', N'Tư vấn an ninh mạng, phòng chống virus/mã độc máy tính, chuyển đổi số cho tổ chức, doanh nghiệp.'),
(N'Nguyễn Tấn Tiến',        N'Tư vấn thiết kế cơ khí, cơ điện tử, robot công nghiệp và y tế, điều khiển tự động.'),
(N'Thái Phương Vũ',         N'Tư vấn công nghệ xử lý nước thải, vật liệu hấp phụ xử lý ô nhiễm nước, thẩm định giá công nghệ môi trường.'),
(N'Phạm Hồng Quách',        N'Tư vấn thẩm định giá công nghệ, đánh giá trình độ công nghệ doanh nghiệp, định giá tài sản trí tuệ và chuyển giao công nghệ.'),
(N'Nguyễn Duy Đạt',         N'Tư vấn kinh tế quốc tế, chuỗi cung ứng - chuỗi giá trị xuất khẩu, chính sách thu hút đầu tư trực tiếp nước ngoài (FDI).');

UPDATE n SET n.DichVu = m.MoTa
FROM dbo.NhaTuVan n
JOIN @MoTa m ON m.FullName = LTRIM(RTRIM(n.FullName))
WHERE ISNULL(n.LanguageId, 1) = 1
  AND NULLIF(LTRIM(RTRIM(n.DichVu)), N'') IS NOT NULL
  AND n.DichVu NOT LIKE N'%[^0-9; ]%';
PRINT N'Số chuyên gia được khôi phục mô tả: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

/* Dòng còn lại chỉ chứa mã (không có mô tả gốc) -> để trống ô mô tả */
UPDATE dbo.NhaTuVan SET DichVu = NULL
WHERE NULLIF(LTRIM(RTRIM(DichVu)), N'') IS NOT NULL
  AND DichVu NOT LIKE N'%[^0-9; ]%';
PRINT N'Số dòng chỉ có mã, đã để trống mô tả: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

COMMIT;
GO

/* Kiểm tra */
SELECT n.TuVanId, n.LanguageId, n.StatusId, n.FullName,
       DichVuDaChon = (SELECT STRING_AGG(d.TenDichVu, N', ') FROM dbo.NhaTuVanDichVu d WHERE d.TuVanId = COALESCE(n.OriginalId, n.TuVanId)),
       MoTa = LEFT(n.DichVu, 80)
FROM dbo.NhaTuVan n
ORDER BY n.LanguageId, n.TuVanId;
GO
