/* =====================================================================
   XOA HO SO NHA TU VAN RAC DO TAI KHOAN "nguoimua" TAO (14/12/2026)
   ---------------------------------------------------------------------
   Ho so rac sinh ra trong dot ra quet bao mat 09-10/2026: ten "Nguoimua Test",
   email testing@example.com, chuoi do loi... lam chuong CMS bao hon 2.600
   "Nha tu van dang ky moi cho duyet".

   Chi xoa ho so THOA CA 3 dieu kien:
     - chu so huu la tai khoan nguoimua
     - trang thai Nhap (StatusId = 1)
     - chua kich hoat (IsActivated = 0 hoac trong)
   kem ban tieng Anh, dich vu, danh gia, luot xem, nhat ky thao tac cua cac ho so do.
   KHONG xoa tai khoan nguoimua, khong dung ho so cua tai khoan khac.

   Cach chay:
     1. Chay nguyen script voi @ThucHien = 0  -> chi xem so luong, khong xoa gi.
     2. Doi chieu so luong, roi sua @ThucHien = 1 va chay lai -> sao luu roi xoa.
   Du lieu da xoa duoc sao luu vao cac bang *_DeletedBackup_20261214,
   khoi phuc bang script khoi-phuc-nha-tu-van-rac-nguoimua.sql.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

DECLARE @ThucHien bit = 0;          -- 0 = chi xem; 1 = sao luu + xoa
DECLARE @GioiHan  int = 3500;       -- chan an toan: qua so nay thi dung, khong xoa

DECLARE @UserId int = (SELECT UserId FROM dbo.Users WHERE UserName = N'nguoimua');
IF @UserId IS NULL
BEGIN
    PRINT N'Khong tim thay tai khoan nguoimua - dung.';
    RETURN;
END

IF OBJECT_ID('tempdb..#Ids') IS NOT NULL DROP TABLE #Ids;
CREATE TABLE #Ids (TuVanId int PRIMARY KEY);

-- Ho so goc (tieng Viet) rac
INSERT INTO #Ids (TuVanId)
SELECT N.TuVanId
FROM dbo.NhaTuVan N
WHERE N.UserId = @UserId
  AND N.StatusId = 1
  AND ISNULL(N.IsActivated, 0) = 0
  AND ISNULL(N.LanguageId, 1) = 1;

-- Ban tieng Anh cua cac ho so tren
INSERT INTO #Ids (TuVanId)
SELECT E.TuVanId
FROM dbo.NhaTuVan E
WHERE E.LanguageId = 2
  AND E.OriginalId IN (SELECT TuVanId FROM #Ids)
  AND E.TuVanId NOT IN (SELECT TuVanId FROM #Ids);

DECLARE @nHoSo int = (SELECT COUNT(*) FROM #Ids);
DECLARE @nDichVu int = (SELECT COUNT(*) FROM dbo.NhaTuVanDichVu WHERE TuVanId IN (SELECT TuVanId FROM #Ids));
DECLARE @nDanhGia int = (SELECT COUNT(*) FROM dbo.EntityRatings WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids));
DECLARE @nLuotXem int = (SELECT COUNT(*) FROM dbo.EntityViewCounters WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids));
DECLARE @nNhatKy int = (SELECT COUNT(*) FROM dbo.EntityActionLogs WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids));

PRINT N'===== SO LUONG SE XOA =====';
PRINT N'Ho so nha tu van (gom ban tieng Anh): ' + CAST(@nHoSo AS nvarchar(20));
PRINT N'Dich vu cua ho so:                     ' + CAST(@nDichVu AS nvarchar(20));
PRINT N'Danh gia:                              ' + CAST(@nDanhGia AS nvarchar(20));
PRINT N'Luot xem:                              ' + CAST(@nLuotXem AS nvarchar(20));
PRINT N'Nhat ky thao tac:                      ' + CAST(@nNhatKy AS nvarchar(20));

-- De doi chieu: ho so trong danh sach xoa ma ten/email KHONG giong mau rac
PRINT N'';
PRINT N'Ho so trong danh sach xoa co ten/email khac mau "Nguoimua Test / testing@example.com" (xem bang ket qua):';
SELECT TOP 50 N.TuVanId, N.FullName, N.Email, N.Created
FROM dbo.NhaTuVan N
WHERE N.TuVanId IN (SELECT TuVanId FROM #Ids)
  AND NOT (N.FullName LIKE N'Nguoimua Test%' AND N.Email LIKE N'testing@example.com%')
ORDER BY N.Created DESC;

-- De doi chieu: ho so Nhap, chua kich hoat cua tai khoan KHAC (se GIU LAI)
SELECT U.UserName AS ChuSoHuu_GiuLai, COUNT(*) AS SoHoSo
FROM dbo.NhaTuVan N
LEFT JOIN dbo.Users U ON U.UserId = N.UserId
WHERE N.StatusId = 1 AND ISNULL(N.IsActivated, 0) = 0 AND ISNULL(N.LanguageId, 1) = 1
  AND N.TuVanId NOT IN (SELECT TuVanId FROM #Ids)
GROUP BY U.UserName
ORDER BY COUNT(*) DESC;

IF @ThucHien = 0
BEGIN
    PRINT N'';
    PRINT N'Dang o che do CHI XEM (@ThucHien = 0) - chua xoa gi.';
    RETURN;
END

IF @nHoSo = 0
BEGIN
    PRINT N'Khong co ho so nao can xoa - dung.';
    RETURN;
END

IF @nHoSo > @GioiHan
BEGIN
    PRINT N'So ho so vuot gioi han an toan ' + CAST(@GioiHan AS nvarchar(20)) + N' - dung, khong xoa.';
    RETURN;
END

IF OBJECT_ID('dbo.NhaTuVan_DeletedBackup_20261214') IS NOT NULL
BEGIN
    PRINT N'Bang sao luu NhaTuVan_DeletedBackup_20261214 da ton tai (script da chay truoc do?) - dung.';
    RETURN;
END

BEGIN TRAN;

    -- Sao luu
    SELECT * INTO dbo.NhaTuVan_DeletedBackup_20261214
    FROM dbo.NhaTuVan WHERE TuVanId IN (SELECT TuVanId FROM #Ids);

    SELECT * INTO dbo.NhaTuVanDichVu_DeletedBackup_20261214
    FROM dbo.NhaTuVanDichVu WHERE TuVanId IN (SELECT TuVanId FROM #Ids);

    SELECT * INTO dbo.EntityRatings_NTV_DeletedBackup_20261214
    FROM dbo.EntityRatings WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);

    SELECT * INTO dbo.EntityViewCounters_NTV_DeletedBackup_20261214
    FROM dbo.EntityViewCounters WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);

    SELECT * INTO dbo.EntityActionLogs_NTV_DeletedBackup_20261214
    FROM dbo.EntityActionLogs WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);

    -- Xoa (bang con truoc, ho so sau)
    DELETE FROM dbo.NhaTuVanDichVu     WHERE TuVanId IN (SELECT TuVanId FROM #Ids);
    DELETE FROM dbo.EntityRatings      WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);
    DELETE FROM dbo.EntityViewCounters WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);
    DELETE FROM dbo.EntityActionLogs   WHERE EntityType = N'NhaTuVan' AND EntityId IN (SELECT TuVanId FROM #Ids);
    DELETE FROM dbo.NhaTuVan           WHERE TuVanId IN (SELECT TuVanId FROM #Ids);
    DECLARE @daXoa int = @@ROWCOUNT;

COMMIT;

PRINT N'';
PRINT N'DA XOA ' + CAST(@daXoa AS nvarchar(20)) + N' ho so nha tu van. Sao luu o cac bang *_DeletedBackup_20261214.';
