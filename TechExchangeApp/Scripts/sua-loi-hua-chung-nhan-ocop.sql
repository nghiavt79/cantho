/*
  L21 bổ sung (07/12/2026): trang /ocop còn hứa "xác thực chứng nhận chất lượng", "Đối chiếu chứng nhận OCOP, VietGAP"
  trong khi hồ sơ sản phẩm không lưu số chứng nhận, VietGAP.
  Sửa: đổi lời câu giới thiệu và bước 3 cho khớp thông tin trang chi tiết đang hiển thị.
  Chạy: sqlcmd ... -f 65001 -i sua-loi-hua-chung-nhan-ocop.sql
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Đặc sản, nông sản và sản phẩm thủ công đạt chứng nhận OCOP của Cần Thơ — mỗi sản phẩm gắn một mã truy xuất riêng để tra cứu đơn vị sản xuất, vùng nguyên liệu và hạng OCOP.',
    En = N'Specialty foods, agricultural products and handicrafts certified OCOP in Can Tho — each product carries its own traceability code to look up the producer, material region and OCOP rating.'
WHERE [Key] = N'ocop.heroDesc';

UPDATE dbo.UiTranslations
SET Vi = N'Kết nối đơn vị sản xuất', En = N'Connect with the producer'
WHERE [Key] = N'ocop.step3Title';

UPDATE dbo.UiTranslations
SET Vi = N'Mở trang đơn vị sản xuất trên Sàn để xem thêm sản phẩm và thông tin liên hệ.',
    En = N'Open the producer page on the Exchange to see more products and contact details.'
WHERE [Key] = N'ocop.step3Desc';

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] IN (N'ocop.heroDesc', N'ocop.step3Title', N'ocop.step3Desc');
GO
