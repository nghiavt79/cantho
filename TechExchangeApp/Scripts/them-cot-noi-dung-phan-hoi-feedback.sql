/*
CMS > Phản hồi: thêm cột ghi nội dung Trung tâm đã phản hồi (ghi chú nội bộ để theo dõi).
Trạng thái trên trang Phản hồi đổi thành: Chờ phản hồi / Đã phản hồi (StatusId 3 = Đã phản hồi).
Chạy TRƯỚC khi chép dll mới (dll mới đọc/ghi cột này). Chạy lại nhiều lần không sao.
sqlcmd -S <server> -d <db> -E -f 65001 -i them-cot-noi-dung-phan-hoi-feedback.sql
*/
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM INFORMATION_SCHEMA.COLUMNS WHERE TABLE_NAME = 'Feedback' AND COLUMN_NAME = 'NoiDungPhanHoi')
BEGIN
    ALTER TABLE dbo.Feedback ADD NoiDungPhanHoi NVARCHAR(MAX) NULL;
    PRINT N'Đã thêm cột Feedback.NoiDungPhanHoi';
END
ELSE
    PRINT N'Cột Feedback.NoiDungPhanHoi đã có';
