/*
  L21 (phản hồi đào tạo 01/12/2026): trang OCOP gắn nhãn "Đã xác thực nguồn gốc" nhưng không có căn cứ
  (không lưu người xác thực, ngày xác thực, số lô, ngày đóng gói).
  Sửa: đổi nhãn thành "Thông tin truy xuất nguồn gốc"; bỏ lời hứa "ngày đóng gói" ở phần hướng dẫn.
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
  Chạy: sqlcmd -S <server> -d <db> -f 65001 -i sua-nhan-ocop-xac-thuc.sql
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Thông tin truy xuất nguồn gốc', En = N'Traceability information'
WHERE [Key] = N'ocop.verified';

UPDATE dbo.UiTranslations
SET Vi = N'Xem thông tin đơn vị sản xuất, vùng nguyên liệu, hạng OCOP.',
    En = N'View producer information, material region and OCOP rating.'
WHERE [Key] = N'ocop.step2Desc';

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] IN (N'ocop.verified', N'ocop.step2Desc');
