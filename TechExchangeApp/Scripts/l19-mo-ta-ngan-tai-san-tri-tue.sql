/*
  L19 (phản hồi đào tạo 01/12/2026): 10 tài sản trí tuệ trên trang Sản phẩm cùng hiện
  câu mẫu "Sản phẩm công nghệ, thiết bị hoặc tài sản trí tuệ sẵn sàng kết nối chuyển giao."
  Nguyên nhân: trang danh sách chỉ đọc cột MoTaNgan; 10 bản ghi này có MoTa nhưng MoTaNgan trống.
  Sửa: điền MoTaNgan (bản tiếng Việt + bản tiếng Anh) soạn từ nội dung MoTa sẵn có.

  - Khớp bản tiếng Việt theo Name + ProductType = 3 + LanguageId = 1 (không phụ thuộc ID);
    bản tiếng Anh nối qua OriginalId.
  - Chỉ điền khi MoTaNgan đang trống -> chạy lại không ghi đè nội dung đã sửa trên CMS.

  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -s "|" -W -i l19-mo-ta-ngan-tai-san-tri-tue.sql -o ket-qua-l19.txt
  Kết quả cuối file phải là 20 dòng có MoTaNgan (10 VI + 10 EN).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF OBJECT_ID('tempdb..#MoTa') IS NOT NULL DROP TABLE #MoTa;
CREATE TABLE #MoTa (Name nvarchar(500) NOT NULL, MoTaNganVi nvarchar(500) NOT NULL, MoTaNganEn nvarchar(500) NOT NULL);

INSERT INTO #MoTa (Name, MoTaNganVi, MoTaNganEn) VALUES
(N'Bộ điều khiển IoT dùng cho thiết bị lọc nước',
 N'Đơn giải pháp hữu ích số 2-2019-00005: bộ điều khiển IoT giám sát, vận hành thiết bị lọc nước từ xa.',
 N'Utility solution application 2-2019-00005: IoT controller for remote monitoring and control of water filters.'),
(N'Máy cán vỏ dừa',
 N'Đơn sáng chế số 1-2017-04153: máy cán, xử lý vỏ dừa phục vụ sơ chế nguyên liệu từ dừa.',
 N'Patent application 1-2017-04153: machine for rolling and processing coconut husks as raw material.'),
(N'Máy tách cuống ớt',
 N'Đơn sáng chế số 1-2019-04725: máy tách cuống ớt tự động, giảm công lao động khi sơ chế ớt.',
 N'Patent application 1-2019-04725: automatic chili stem remover that cuts manual labour in chili processing.'),
(N'Phương pháp mô phỏng liên kết phân tử Xystein trên bề mặt kim loại bạc',
 N'Bằng độc quyền sáng chế số 54675: mô phỏng liên kết Cystein trên bề mặt bạc, ứng dụng vật liệu nano.',
 N'Patent No. 54675: simulation of cysteine binding on silver surfaces, applicable to nanomaterials.'),
(N'Phương pháp sản xuất giống tôm càng xanh',
 N'Đơn sáng chế số 1-2010-01458: phương pháp sản xuất, ương giống tôm càng xanh cho nuôi thủy sản.',
 N'Patent application 1-2010-01458: method for producing and nursing giant freshwater prawn seed.'),
(N'Quy trình chế biến nước ép gấc - cà rốt',
 N'Đơn sáng chế số 1-2017-01652: quy trình chế biến nước ép gấc – cà rốt giàu beta-carotene.',
 N'Patent application 1-2017-01652: process for making beta-carotene-rich gac and carrot juice.'),
(N'Quy trình nuôi tôm thẻ chân trắng siêu thâm canh trong hệ thống tuần hoàn kết hợp đa loài',
 N'Bằng độc quyền giải pháp hữu ích số 4743: nuôi tôm thẻ siêu thâm canh, tuần hoàn nước, kết hợp đa loài.',
 N'Utility solution No. 4743: super-intensive whiteleg shrimp farming with recirculating water and multi-species.'),
(N'Quy trình xử lý nước cấp sinh hoạt bằng plasma lạnh',
 N'Đơn sáng chế số 1-2018-04189: quy trình dùng plasma lạnh xử lý, khử trùng nước cấp sinh hoạt.',
 N'Patent application 1-2018-04189: process using cold plasma to treat and disinfect domestic water supply.'),
(N'Thiết bị đo kích thước ô tô tự động, không tiếp xúc',
 N'Đơn sáng chế số 1-2019-03118: thiết bị đo kích thước ô tô tự động, không tiếp xúc, dùng trong kiểm định.',
 N'Patent application 1-2019-03118: automatic non-contact vehicle dimension measuring device for inspection.'),
(N'Thiết bị tước chỉ xơ dừa',
 N'Đơn sáng chế số 1-2017-04842: thiết bị tách chỉ xơ từ vỏ dừa cho ngành chế biến sản phẩm dừa.',
 N'Patent application 1-2017-04842: device for stripping coir fibre from coconut husks for coconut processing.');

-- Tên không tìm thấy trên CSDL này (nếu có thì báo lại, không cập nhật)
SELECT N'KHÔNG TÌM THẤY' AS CanhBao, m.Name
FROM #MoTa m
WHERE NOT EXISTS (SELECT 1 FROM dbo.SanPhamCNTB s WHERE s.Name = m.Name AND s.ProductType = 3 AND s.LanguageId = 1);

BEGIN TRAN;

UPDATE s SET s.MoTaNgan = m.MoTaNganVi
FROM dbo.SanPhamCNTB s
JOIN #MoTa m ON m.Name = s.Name
WHERE s.ProductType = 3 AND s.LanguageId = 1
  AND NULLIF(LTRIM(RTRIM(s.MoTaNgan)), N'') IS NULL;
PRINT N'Bản tiếng Việt đã điền: ' + CAST(@@ROWCOUNT AS nvarchar(10));

UPDATE en SET en.MoTaNgan = m.MoTaNganEn
FROM dbo.SanPhamCNTB en
JOIN dbo.SanPhamCNTB vi ON vi.ID = en.OriginalId AND vi.ProductType = 3 AND vi.LanguageId = 1
JOIN #MoTa m ON m.Name = vi.Name
WHERE en.LanguageId = 2
  AND NULLIF(LTRIM(RTRIM(en.MoTaNgan)), N'') IS NULL;
PRINT N'Bản tiếng Anh đã điền: ' + CAST(@@ROWCOUNT AS nvarchar(10));

COMMIT;

-- Kiểm tra
SELECT s.ID, s.LanguageId, s.StatusId, s.Name, s.MoTaNgan
FROM dbo.SanPhamCNTB s
WHERE s.ProductType = 3
ORDER BY s.LanguageId, s.ID;

DROP TABLE #MoTa;
