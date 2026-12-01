/*
  L03 (phản hồi đào tạo 01/12/2026): tìm không dấu gần như không ra kết quả.
  Nguyên nhân: catalog toàn văn FTC_SearchIndex bật phân biệt dấu; cột RemovedUnicode trống.
  Sửa:
    1. Tắt phân biệt dấu của catalog (gõ "gao" khớp "gạo", "may say" khớp "máy sấy").
    2. Cột RemovedUnicode = Title + Description + Contents với đ/Đ đổi thành d/D
       (chữ đ không phải dấu nên catalog không tự bỏ được: "dien" khớp "điện").
    3. Trigger tự điền RemovedUnicode cho mọi dòng thêm/sửa về sau.
  Chạy lại nhiều lần không sao. Chạy: sqlcmd -S <server> -d <db> -f 65001 -i sua-tim-kiem-khong-dau.sql
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.trg_SearchIndexContents_RemovedUnicode', 'TR') IS NOT NULL
    DROP TRIGGER dbo.trg_SearchIndexContents_RemovedUnicode;
GO

CREATE TRIGGER dbo.trg_SearchIndexContents_RemovedUnicode
ON dbo.SearchIndexContents
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    IF TRIGGER_NESTLEVEL(@@PROCID) > 1 RETURN;
    IF UPDATE(RemovedUnicode) AND NOT UPDATE(Title) AND NOT UPDATE(Description) AND NOT UPDATE(Contents) RETURN;

    UPDATE s
    SET RemovedUnicode = REPLACE(REPLACE(
            ISNULL(s.Title, N'') + N' ' + ISNULL(s.Description, N'') + N' ' + ISNULL(s.Contents, N''),
            N'đ', N'd'), N'Đ', N'D')
    FROM dbo.SearchIndexContents s
    INNER JOIN inserted i ON i.Id = s.Id;
END
GO

-- Điền cho dữ liệu hiện có
UPDATE dbo.SearchIndexContents
SET RemovedUnicode = REPLACE(REPLACE(
        ISNULL(Title, N'') + N' ' + ISNULL(Description, N'') + N' ' + ISNULL(Contents, N''),
        N'đ', N'd'), N'Đ', N'D');
PRINT N'Đã điền RemovedUnicode: ' + CAST(@@ROWCOUNT AS NVARCHAR(20)) + N' dòng';
GO

-- Tắt phân biệt dấu và dựng lại chỉ mục (chạy nền, vài phút)
IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = 'FTC_SearchIndex' AND is_accent_sensitivity_on = 1)
BEGIN
    ALTER FULLTEXT CATALOG FTC_SearchIndex REBUILD WITH ACCENT_SENSITIVITY = OFF;
    PRINT N'Đã tắt phân biệt dấu, catalog đang dựng lại';
END
ELSE
BEGIN
    ALTER FULLTEXT INDEX ON dbo.SearchIndexContents START FULL POPULATION;
    PRINT N'Catalog đã không phân biệt dấu, đã cho đánh chỉ mục lại';
END
GO

-- Kiểm tra: đợi đến khi trạng thái = 0 (Idle) rồi thử tìm
SELECT FULLTEXTCATALOGPROPERTY('FTC_SearchIndex', 'PopulateStatus') AS PopulateStatus_0_la_xong,
       FULLTEXTCATALOGPROPERTY('FTC_SearchIndex', 'ItemCount') AS ItemCount;
GO
