/* =====================================================================
   KHOI PHUC ho so nha tu van da xoa bang xoa-nha-tu-van-rac-nguoimua.sql
   Chep lai du lieu tu cac bang *_DeletedBackup_20261214 ve bang goc,
   giu nguyen ma ho so cu. Chi chay khi can quay lai.
   ===================================================================== */
SET NOCOUNT ON;
SET XACT_ABORT ON;

IF OBJECT_ID('dbo.NhaTuVan_DeletedBackup_20261214') IS NULL
BEGIN
    PRINT N'Khong co bang sao luu NhaTuVan_DeletedBackup_20261214 - dung.';
    RETURN;
END

DECLARE @cot nvarchar(max), @sql nvarchar(max);

BEGIN TRAN;

    -- 1. Ho so nha tu van (giu ma TuVanId cu)
    SELECT @cot = STRING_AGG(QUOTENAME(name), ',') FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.NhaTuVan') AND is_computed = 0
      AND name IN (SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('dbo.NhaTuVan_DeletedBackup_20261214'));
    SET @sql = N'SET IDENTITY_INSERT dbo.NhaTuVan ON;
        INSERT INTO dbo.NhaTuVan (' + @cot + N') SELECT ' + @cot + N' FROM dbo.NhaTuVan_DeletedBackup_20261214 B
        WHERE NOT EXISTS (SELECT 1 FROM dbo.NhaTuVan N WHERE N.TuVanId = B.TuVanId);
        PRINT N''Ho so nha tu van: '' + CAST(@@ROWCOUNT AS nvarchar(20));
        SET IDENTITY_INSERT dbo.NhaTuVan OFF;';
    EXEC sp_executesql @sql;

    -- 2. Dich vu, danh gia, nhat ky (giu Id cu), luot xem
    DECLARE @bang TABLE (Goc sysname, SaoLuu sysname, CoIdentity bit);
    INSERT INTO @bang VALUES
        ('NhaTuVanDichVu',     'NhaTuVanDichVu_DeletedBackup_20261214',         1),
        ('EntityRatings',      'EntityRatings_NTV_DeletedBackup_20261214',      1),
        ('EntityActionLogs',   'EntityActionLogs_NTV_DeletedBackup_20261214',   1),
        ('EntityViewCounters', 'EntityViewCounters_NTV_DeletedBackup_20261214', 0);

    DECLARE @goc sysname, @saoLuu sysname, @id bit;
    DECLARE c CURSOR LOCAL FAST_FORWARD FOR SELECT Goc, SaoLuu, CoIdentity FROM @bang;
    OPEN c;
    FETCH NEXT FROM c INTO @goc, @saoLuu, @id;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        IF OBJECT_ID('dbo.' + @saoLuu) IS NOT NULL
        BEGIN
            SELECT @cot = STRING_AGG(QUOTENAME(name), ',') FROM sys.columns
            WHERE object_id = OBJECT_ID('dbo.' + @goc) AND is_computed = 0
              AND name IN (SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('dbo.' + @saoLuu));
            SET @sql = CASE WHEN @id = 1 THEN N'SET IDENTITY_INSERT dbo.' + QUOTENAME(@goc) + N' ON; ' ELSE N'' END
                     + N'INSERT INTO dbo.' + QUOTENAME(@goc) + N' (' + @cot + N') SELECT ' + @cot + N' FROM dbo.' + QUOTENAME(@saoLuu) + N'; '
                     + N'PRINT N''' + @goc + N': '' + CAST(@@ROWCOUNT AS nvarchar(20)); '
                     + CASE WHEN @id = 1 THEN N'SET IDENTITY_INSERT dbo.' + QUOTENAME(@goc) + N' OFF;' ELSE N'' END;
            EXEC sp_executesql @sql;
        END
        FETCH NEXT FROM c INTO @goc, @saoLuu, @id;
    END
    CLOSE c; DEALLOCATE c;

COMMIT;

PRINT N'Da khoi phuc. Co the giu cac bang sao luu de doi chieu, hoac xoa sau khi kiem tra.';
