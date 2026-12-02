/*
  L02, L10 (phản hồi đào tạo 01/12/2026) – CHẠY LÀ ÁP DỤNG NGAY. Sao lưu CSDL trước khi chạy.

  L02: ẩn 4 hồ sơ nhà cung ứng thử (địa chỉ, số điện thoại, email giả hoặc trùng địa chỉ Trung tâm):
       8956 "Công ty TNHH Huy Đức Lâm" (địa chỉ 166 Nguyễn Văn Cừ, email cá nhân),
       8958 "CÔNG TY TNHH DỊCH VỤ THƯƠNG MẠI ABC" (ĐT 0456789123), 8959 "Công ty a ă â" (ĐT 821214),
       17930 "Nhà cung cấp bán 2" (Nguyen Van B, nguoiban02@gmail.com, địa chỉ "123")
       - tắt kích hoạt cả bản tiếng Anh (OriginalId), chuyển sản phẩm đang xuất bản của các đơn vị này sang Nháp,
         xóa dòng tra cứu tương ứng.
  L10: sàn chưa đăng ký giám sát EMC -> để trống tham số EMC_SITE_ID: không gửi dữ liệu EMC,
       không hiện biểu tượng "Đã kết nối EMC" (có hiệu lực sau tối đa 1 phút).

  Chạy: sqlcmd -S <server> -d <database> -U <user> -P <pwd> -f 65001 -I -b -W -i an-ncc-thu-va-go-emc.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;

PRINT N'CSDL đang chạy: ' + DB_NAME() + N' – lúc ' + CONVERT(NVARCHAR(20), GETDATE(), 120);

DECLARE @NCU TABLE (Id INT PRIMARY KEY);
INSERT INTO @NCU SELECT CungUngId FROM dbo.NhaCungUng
WHERE CungUngId IN (8956, 8958, 8959, 17930) OR OriginalId IN (8956, 8958, 8959, 17930);

DECLARE @SP TABLE (Id INT PRIMARY KEY);
INSERT INTO @SP SELECT ID FROM dbo.SanPhamCNTB
WHERE StatusId = 3 AND NCUId IN (SELECT Id FROM @NCU);

PRINT N'== Sẽ xử lý:';
SELECT N'Nhà cung ứng -> Tắt' AS Viec, n.CungUngId AS Id, n.LanguageId, LEFT(n.FullName, 80) AS Ten
FROM dbo.NhaCungUng n JOIN @NCU x ON x.Id = n.CungUngId
UNION ALL
SELECT N'Sản phẩm của đơn vị trên -> Nháp', s.ID, s.LanguageId, LEFT(s.Name, 80)
FROM dbo.SanPhamCNTB s JOIN @SP x ON x.Id = s.ID
ORDER BY 1, 2;

BEGIN TRAN;

    UPDATE dbo.NhaCungUng SET IsActivated = 0, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE CungUngId IN (SELECT Id FROM @NCU) AND ISNULL(IsActivated, 0) = 1;
    PRINT N'Nhà cung ứng đã tắt: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.SanPhamCNTB SET StatusId = 1, Modified = GETDATE()
    WHERE ID IN (SELECT Id FROM @SP);
    PRINT N'Sản phẩm đã chuyển Nháp: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE FROM dbo.SearchIndexContents
    WHERE (RefId IN (SELECT Id FROM @NCU) AND TypeName = N'Nhà cung ứng')
       OR (RefId IN (SELECT Id FROM @SP) AND TypeName IN (N'Công nghệ', N'Thiết bị', N'Tài sản trí tuệ', N'OCOP'));
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    IF EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'EMC_SITE_ID')
        UPDATE dbo.SYS_PARAMETERS SET Val = N'' WHERE Name = 'EMC_SITE_ID';
    ELSE
        INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
        VALUES ('EMC_SITE_ID', N'', N'Mã site giám sát EMC (Trung tâm giám sát Chính phủ số) gắn ở mọi trang; để trống thì không gửi dữ liệu EMC và không hiện biểu tượng "Đã kết nối EMC"', 0, 1, 'GIAO DIEN', 1, 0);
    PRINT N'Đã để trống EMC_SITE_ID (gỡ biểu tượng EMC).';

COMMIT;

PRINT N'== Kiểm tra sau khi chạy (đúng thì NccConHien = 0, SanPhamConXuatBan = 0, EMC_SITE_ID trống):';
SELECT
    (SELECT COUNT(*) FROM dbo.NhaCungUng WHERE CungUngId IN (SELECT Id FROM @NCU) AND IsActivated = 1) AS NccConHien,
    (SELECT COUNT(*) FROM dbo.SanPhamCNTB WHERE StatusId = 3 AND NCUId IN (SELECT Id FROM @NCU)) AS SanPhamConXuatBan,
    N'[' + ISNULL((SELECT Val FROM dbo.SYS_PARAMETERS WHERE Name = 'EMC_SITE_ID'), N'(chưa có)') + N']' AS EMC_SITE_ID;
