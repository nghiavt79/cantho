/* =====================================================================
   CAP NHAT MEKONGX.VN 22/12/2026 - chay 1 lan, truoc khi chep dll
   ---------------------------------------------------------------------
   1. Kiem tra bang XuatXu co cot Code, Description (man hinh Danh muc xuat xu can).
      Thieu thi dung ngay, khong sua gi.
   2. Tham so SEARCH_INDEX_SYNC_MINUTES = 5 (chua co thi them, co roi thi dat lai 5).
   3. Don khoang trang an (U+00A0) o ten xuat xu tieng Viet va tieng Anh.
      Sao luu ten cu vao bang XuatXu_Backup_20261222. Khoi phuc:
        UPDATE X SET X.Title = B.Title, X.Description = B.Description
        FROM dbo.XuatXu X JOIN dbo.XuatXu_Backup_20261222 B ON B.Id = X.Id;
   Chay lai nhieu lan khong sao (lan sau bao "Khong con gi can don").
   CACH CHAY (bat buoc -f 65001):
     sqlcmd -S <server> -d <CSDL> -E -f 65001 -I -s "|" -W -i cap-nhat-2026-12-22.sql -o ket-qua.txt
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET NOEXEC OFF;

PRINT N'===== 1. KIEM TRA BANG XUAT XU =====';
-- Man hinh Danh muc xuat xu can 2 cot nay
IF COL_LENGTH('dbo.XuatXu', 'Code') IS NULL OR COL_LENGTH('dbo.XuatXu', 'Description') IS NULL
BEGIN
    PRINT N'Bang XuatXu THIEU cot Code hoac Description - dung, chua sua gi. Man hinh Danh muc xuat xu cung se bao loi.';
    SET NOEXEC ON;
END
GO

PRINT N'';
PRINT N'===== 2. THAM SO CHI MUC TIM KIEM =====';
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'SEARCH_INDEX_SYNC_MINUTES')
BEGIN
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('SEARCH_INDEX_SYNC_MINUTES', N'5',
            N'Số phút giữa hai lần tự cập nhật chỉ mục tìm kiếm. 0 = tắt phần định kỳ (vẫn cập nhật ngay khi lưu từng mục)',
            0, 1, 'SAN PHAM', 1, 0);
    PRINT N'Đã thêm tham số SEARCH_INDEX_SYNC_MINUTES = 5.';
END
ELSE
BEGIN
    UPDATE dbo.SYS_PARAMETERS SET Val = N'5', Activated = 1
    WHERE Name = 'SEARCH_INDEX_SYNC_MINUTES';
    PRINT N'Đã đặt lại SEARCH_INDEX_SYNC_MINUTES = 5.';
END

SELECT Name, Val, Activated FROM dbo.SYS_PARAMETERS WHERE Name = 'SEARCH_INDEX_SYNC_MINUTES';
GO

PRINT N'';
PRINT N'===== 3. DON KHOANG TRANG AN O DANH MUC XUAT XU =====';
DECLARE @ThucHien bit = 1;          -- 1 = sao luu + sua; doi 0 neu chi muon xem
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
