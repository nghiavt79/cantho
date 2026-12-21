/* =====================================================================
   DON KHOANG TRANG AN O DANH MUC XUAT XU (22/12/2026)
   ---------------------------------------------------------------------
   Mot so ten nuoc (Monaco, Niue, Montserrat...) dinh khoang trang an
   (ma U+00A0) o dau nen bi xep len dau danh sach. Script doi khoang trang
   an thanh khoang trang thuong roi cat hai dau, o ca ten tieng Viet (Title)
   va ten tieng Anh (Description). Khong xoa dong nao, khong doi Id.

   Cach chay:
     1. Chay nguyen script voi @ThucHien = 0 -> chi xem, khong sua gi.
     2. Doi chieu, roi sua @ThucHien = 1 va chay lai -> sao luu roi sua.
   Du lieu cu luu o bang XuatXu_Backup_20261222. Khoi phuc:
     UPDATE X SET X.Title = B.Title, X.Description = B.Description
     FROM dbo.XuatXu X JOIN dbo.XuatXu_Backup_20261222 B ON B.Id = X.Id;
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET NOEXEC OFF;

-- Man hinh Danh muc xuat xu can 2 cot nay
IF COL_LENGTH('dbo.XuatXu', 'Code') IS NULL OR COL_LENGTH('dbo.XuatXu', 'Description') IS NULL
BEGIN
    PRINT N'Bang XuatXu THIEU cot Code hoac Description - dung, chua sua gi. Man hinh Danh muc xuat xu cung se bao loi.';
    SET NOEXEC ON;
END
GO

DECLARE @ThucHien bit = 0;          -- 0 = chi xem; 1 = sao luu + sua
DECLARE @An nchar(1) = NCHAR(160);

IF OBJECT_ID('tempdb..#Sua') IS NOT NULL DROP TABLE #Sua;
SELECT Id, Title, Description,
       LTRIM(RTRIM(REPLACE(Title COLLATE Latin1_General_BIN2, @An, N' ')))       AS TitleMoi,
       LTRIM(RTRIM(REPLACE(Description COLLATE Latin1_General_BIN2, @An, N' '))) AS DescriptionMoi
INTO #Sua
FROM dbo.XuatXu;

-- So theo do dai: moi thay doi deu lam chuoi ngan di, hoac con ky tu an o giua
DELETE FROM #Sua
WHERE ISNULL(DATALENGTH(Title), 0) = ISNULL(DATALENGTH(TitleMoi), 0)
  AND ISNULL(DATALENGTH(Description), 0) = ISNULL(DATALENGTH(DescriptionMoi), 0)
  AND ISNULL(CHARINDEX(@An, Title COLLATE Latin1_General_BIN2), 0) = 0
  AND ISNULL(CHARINDEX(@An, Description COLLATE Latin1_General_BIN2), 0) = 0;

DECLARE @n int = (SELECT COUNT(*) FROM #Sua);
PRINT N'So xuat xu can don: ' + CAST(@n AS nvarchar(20));
SELECT Id, TitleMoi AS TenSauKhiDon, DescriptionMoi AS TenTiengAnhSauKhiDon FROM #Sua ORDER BY TitleMoi;

-- De doi chieu: ten sau khi don bi trung voi dong khac (nen xu ly tay tren man hinh)
SELECT S.Id, S.TitleMoi AS TenBiTrung, X.Id AS TrungVoiId
FROM #Sua S JOIN dbo.XuatXu X ON X.Id <> S.Id AND X.Title = S.TitleMoi COLLATE DATABASE_DEFAULT;

IF @n = 0
BEGIN
    PRINT N'Khong con gi can don - dung.';
    RETURN;
END
IF @ThucHien = 0
BEGIN
    PRINT N'Dang o che do CHI XEM (@ThucHien = 0) - chua sua gi.';
    RETURN;
END
IF OBJECT_ID('dbo.XuatXu_Backup_20261222') IS NOT NULL
BEGIN
    PRINT N'Bang sao luu XuatXu_Backup_20261222 da ton tai (script da chay truoc do?) - dung.';
    RETURN;
END

BEGIN TRAN;
    SELECT Id, Title, Description INTO dbo.XuatXu_Backup_20261222
    FROM dbo.XuatXu WHERE Id IN (SELECT Id FROM #Sua);

    UPDATE X SET X.Title = S.TitleMoi, X.Description = S.DescriptionMoi
    FROM dbo.XuatXu X JOIN #Sua S ON S.Id = X.Id;
    DECLARE @daSua int = @@ROWCOUNT;
COMMIT;

PRINT N'DA DON ' + CAST(@daSua AS nvarchar(20)) + N' xuat xu. Du lieu cu o bang XuatXu_Backup_20261222.';
GO
SET NOEXEC OFF;
