/*
  Tham số tự cập nhật chỉ mục tìm kiếm — chạy trên máy chủ:
    - SEARCH_INDEX_SYNC_MINUTES = 5: số phút giữa hai lần tự rà lại chỉ mục tìm kiếm (0 = tắt phần định kỳ).
  Chưa có tham số thì thêm mới; đã có thì đặt lại giá trị 5 và bật tham số.
  Chạy lại nhiều lần không sao. Chạy trước hay sau khi chép bản mới đều được.
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-chi-muc-tim-kiem.sql -o ket-qua.txt
*/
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
