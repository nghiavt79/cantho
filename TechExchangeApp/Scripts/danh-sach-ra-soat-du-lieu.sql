/*
  L07, L14, L15 (phản hồi đào tạo 01/12/2026): danh sách để Trung tâm rà, bổ sung. Chỉ đọc, không sửa gì.
  Chạy: sqlcmd -S <server> -d <db> -f 65001 -s "|" -W -i danh-sach-ra-soat-du-lieu.sql -o danh-sach-ra-soat.txt
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

PRINT N'== L07: địa chỉ còn ghi quận/huyện (OCOP, nhà cung ứng đang công khai)';
SELECT N'OCOP' AS Loai, s.ID AS Id, s.Name AS Ten, s.DiaChi
FROM dbo.SanPhamCNTB s
WHERE s.LanguageId = 1 AND s.StatusId = 3 AND s.ProductType = 4
  AND (s.DiaChi LIKE N'%quận%' OR s.DiaChi LIKE N'%huyện%' OR s.DiaChi LIKE N'%Q.%' OR s.DiaChi LIKE N'%H.%')
UNION ALL
SELECT N'Nhà cung ứng', n.CungUngId, n.FullName, n.DiaChi
FROM dbo.NhaCungUng n
WHERE n.LanguageId = 1 AND n.IsActivated = 1
  AND (n.DiaChi LIKE N'%quận%' OR n.DiaChi LIKE N'%huyện%' OR n.DiaChi LIKE N'%Q.%' OR n.DiaChi LIKE N'%H.%')
ORDER BY 1, 2;

PRINT N'== L14: sản phẩm OCOP đang công khai chưa có ảnh';
SELECT s.ID AS Id, s.Name AS Ten, s.HoTen AS DonViSanXuat
FROM dbo.SanPhamCNTB s
WHERE s.LanguageId = 1 AND s.StatusId = 3 AND s.ProductType = 4 AND ISNULL(s.QuyTrinhHinhAnh, N'') = N''
ORDER BY s.ID;

PRINT N'== L15: hồ sơ chuyên gia đang công khai – kiểm ảnh, chức vụ, cơ quan, lĩnh vực, kinh nghiệm';
SELECT t.TuVanId AS Id, t.FullName AS HoTen,
       CASE WHEN ISNULL(t.HinhDaiDien, N'') = N'' THEN N'Thiếu ảnh' ELSE N'Có ảnh (cần xem có phải chân dung)' END AS Anh,
       ISNULL(t.HocHam, N'') AS HocHam, ISNULL(t.ChucVu, N'') AS ChucVu, ISNULL(t.CoQuan, N'') AS CoQuan,
       CASE WHEN LEN(ISNULL(CAST(t.KinhNghiem AS NVARCHAR(MAX)), N'')) < 50 THEN N'Thiếu/sơ sài' ELSE N'Có' END AS KinhNghiem
FROM dbo.NhaTuVan t
WHERE t.LanguageId = 1 AND t.StatusId = 3
ORDER BY t.TuVanId;
