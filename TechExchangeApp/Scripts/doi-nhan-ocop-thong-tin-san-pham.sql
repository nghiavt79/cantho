/*
Trang chi tiết OCOP: đổi nhãn khung bên phải "Thông tin truy xuất nguồn gốc" thành "Thông tin sản phẩm"
theo yêu cầu Trung tâm (09/12/2026). Chỉ đổi dữ liệu, không cần chép dll.
Chạy xong khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
Cách khác không cần chạy script: CMS > Chuỗi giao diện (i18n) > tìm khóa ocop.verified > Sửa > Lưu.
sqlcmd -S <server> -d <db> -E -f 65001 -i doi-nhan-ocop-thong-tin-san-pham.sql
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Thông tin sản phẩm', En = N'Product information'
WHERE [Key] = N'ocop.verified';

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] = N'ocop.verified';
GO
