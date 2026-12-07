/*
  CẬP NHẬT MEKONGX.VN – GỘP 1 SCRIPT (phản hồi sau đào tạo, lần 2)
  Phần 1: N08 tách dịch vụ chuyên gia sang bảng NhaTuVanDichVu            (chạy lại được)
  Phần 2: L19 mô tả ngắn cho 10 tài sản trí tuệ                           (chạy lại được, chỉ điền ô trống)
  Phần 3: L21 đổi lời câu giới thiệu và bước 3 trang /ocop                (chạy lại được)
  Phần 4: Email admin và hạn phản hồi (SLA) các bước giao dịch – tham số   (chạy lại được, không ghi đè giá trị đã nhập)
  Phần 5: H02 đơn đặt mua – bảng lịch sử, khiếu nại / đổi trả             (chạy lại được)
  Phần 6: H03 thời hạn lưu hội thoại trợ lý AI – tham số                   (chạy lại được, mặc định 0 = không xóa)

  Chạy TRƯỚC khi chép TechExchangeApp.dll mới (bản mới đọc bảng NhaTuVanDichVu, OcopOrderHistories, OcopOrderComplaints).
  CÁCH CHẠY (bắt buộc -f 65001 -I):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i cap-nhat-phan-hoi-dao-tao-lan-2.sql -o ket-qua.txt
  Kết quả đúng (trong ket-qua.txt), không có dòng "Msg ..." (lỗi):
    Phần 1: "Số chuyên gia được khôi phục mô tả: 7" (dự kiến lần chạy đầu).
    Phần 2: "Bản tiếng Việt đã điền: 10", "Bản tiếng Anh đã điền: <số>" (chạy lại = 0).
    Phần 3: 3 dòng ocop.heroDesc, ocop.step3Title, ocop.step3Desc có lời mới.
    Phần 4: 3 tham số WORKFLOW_ADMIN_EMAILS (trống), WORKFLOW_SLA_ENABLED (false), WORKFLOW_SLA_HOURS (trống); 3 dòng proj.nav.sla*.
    Phần 5: "Đã tạo bảng OcopOrderHistories.", "Đã tạo bảng OcopOrderComplaints.", số đơn ghi bù lịch sử; dòng SoDon|SoDongLichSu|SoKhieuNai.
    Phần 6: tham số AI_CHAT_RETENTION_DAYS = 0.
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO

/* ======================================================================
   PHẦN 1 – N08 tách dịch vụ chuyên gia sang bảng NhaTuVanDichVu
   (nguồn: n08-tach-dich-vu-chuyen-gia.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 1 – N08 tách dịch vụ chuyên gia sang bảng NhaTuVanDichVu ########';
GO
/*
  N08: Lưu hồ sơ chuyên gia làm mất mô tả dịch vụ; trang chủ in mã số dịch vụ ("– 28").
  Nguyên nhân: ô NhaTuVan.DichVu vừa chứa mô tả bằng chữ (dữ liệu cũ), vừa chứa mã dịch vụ (CMS ghi khi tích chọn).
  Sửa:
    1. Tạo bảng NhaTuVanDichVu (TuVanId, DichVuId, TenDichVu): lưu cả mã và tên dịch vụ đã chọn.
       TuVanId là bản gốc tiếng Việt; bản tiếng Anh dùng chung qua OriginalId.
    2. Chuyển các mã đang nằm trong ô DichVu sang bảng mới.
    3. Ô DichVu chỉ giữ mô tả bằng chữ: khôi phục mô tả cho chuyên gia đã bị ghi đè bằng mã
       (đối chiếu theo họ tên, nội dung lấy từ hồ sơ gốc); dòng không có mô tả thì để trống.
  Sao lưu: bảng NhaTuVan_DichVu_Backup_20261206 (TuVanId, DichVu cũ) – chỉ tạo ở lần chạy đầu.
  Chạy lại nhiều lần không sao. Phải chạy TRƯỚC khi chép bản ứng dụng mới.

  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -s "|" -W -i n08-tach-dich-vu-chuyen-gia.sql -o ket-qua-n08.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.NhaTuVanDichVu', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.NhaTuVanDichVu (
        Id        INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_NhaTuVanDichVu PRIMARY KEY,
        TuVanId   INT NOT NULL,
        DichVuId  INT NOT NULL,
        TenDichVu NVARCHAR(500) NOT NULL CONSTRAINT DF_NhaTuVanDichVu_Ten DEFAULT (N'')
    );
    CREATE UNIQUE INDEX UX_NhaTuVanDichVu ON dbo.NhaTuVanDichVu (TuVanId, DichVuId);
    CREATE INDEX IX_NhaTuVanDichVu_DichVuId ON dbo.NhaTuVanDichVu (DichVuId, TuVanId);
    PRINT N'Đã tạo bảng NhaTuVanDichVu.';
END
GO

IF OBJECT_ID('dbo.NhaTuVan_DichVu_Backup_20261206', 'U') IS NULL
BEGIN
    SELECT TuVanId, LanguageId, FullName, DichVu, GETDATE() AS BackupAt
    INTO dbo.NhaTuVan_DichVu_Backup_20261206
    FROM dbo.NhaTuVan;
    PRINT N'Đã sao lưu ô DichVu vào NhaTuVan_DichVu_Backup_20261206.';
END
GO

BEGIN TRAN;

/* 2. Mã trong ô DichVu (chỉ gồm chữ số và dấu ;) -> bảng mới, gắn với bản gốc tiếng Việt */
;WITH MaCu AS (
    SELECT COALESCE(n.OriginalId, n.TuVanId) AS RootId, TRY_CAST(LTRIM(RTRIM(s.value)) AS INT) AS DichVuId
    FROM dbo.NhaTuVan n
    CROSS APPLY STRING_SPLIT(n.DichVu, ';') s
    WHERE NULLIF(LTRIM(RTRIM(n.DichVu)), N'') IS NOT NULL
      AND n.DichVu NOT LIKE N'%[^0-9; ]%'
)
INSERT INTO dbo.NhaTuVanDichVu (TuVanId, DichVuId, TenDichVu)
SELECT DISTINCT m.RootId, m.DichVuId, c.Title
FROM MaCu m
JOIN dbo.Category c ON c.CatId = m.DichVuId AND c.ParentId = 2 AND c.LanguageId = 1
WHERE m.DichVuId > 0
  AND NOT EXISTS (SELECT 1 FROM dbo.NhaTuVanDichVu d WHERE d.TuVanId = m.RootId AND d.DichVuId = m.DichVuId);
PRINT N'Số dòng dịch vụ đã chuyển sang bảng mới: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

/* 3. Khôi phục mô tả bằng chữ cho dòng tiếng Việt đang chứa mã số */
DECLARE @MoTa TABLE (FullName NVARCHAR(200) NOT NULL, MoTa NVARCHAR(1000) NOT NULL);
INSERT INTO @MoTa (FullName, MoTa) VALUES
(N'Nhan Minh Trí',          N'Tư vấn công nghệ sau thu hoạch, hóa học thực phẩm, hợp tác nghiên cứu quốc tế (Bỉ, Úc).'),
(N'Nguyễn Văn Mười',        N'Tư vấn công nghệ bảo quản và chế biến thực phẩm, xây dựng quy trình sản xuất cho doanh nghiệp nông sản - thực phẩm.'),
(N'Nguyễn Chí Ngôn',        N'Tư vấn tự động hóa, điều khiển thông minh, IoT, thị giác máy, ứng dụng AI trong nông nghiệp và công nghiệp.'),
(N'Nguyễn Hoài Anh',        N'Tư vấn thiết kế đồ họa - quảng cáo, ứng dụng công nghệ AR/VR trong mỹ thuật ứng dụng và truyền thông.'),
(N'Nguyễn Thị Lang',        N'Tư vấn chọn tạo giống lúa (chống chịu mặn, hạn, ngập, phẩm chất cao), ứng dụng chỉ thị phân tử trong chọn giống cây trồng.'),
(N'Nguyễn Hữu Hiệp',        N'Tư vấn phân lập, tuyển chọn vi sinh vật (cố định đạm, nội sinh, kháng khuẩn) phục vụ nông nghiệp và xử lý môi trường.'),
(N'Trương Minh Nhật Quang', N'Tư vấn an ninh mạng, phòng chống virus/mã độc máy tính, chuyển đổi số cho tổ chức, doanh nghiệp.'),
(N'Nguyễn Tấn Tiến',        N'Tư vấn thiết kế cơ khí, cơ điện tử, robot công nghiệp và y tế, điều khiển tự động.'),
(N'Thái Phương Vũ',         N'Tư vấn công nghệ xử lý nước thải, vật liệu hấp phụ xử lý ô nhiễm nước, thẩm định giá công nghệ môi trường.'),
(N'Phạm Hồng Quách',        N'Tư vấn thẩm định giá công nghệ, đánh giá trình độ công nghệ doanh nghiệp, định giá tài sản trí tuệ và chuyển giao công nghệ.'),
(N'Nguyễn Duy Đạt',         N'Tư vấn kinh tế quốc tế, chuỗi cung ứng - chuỗi giá trị xuất khẩu, chính sách thu hút đầu tư trực tiếp nước ngoài (FDI).');

UPDATE n SET n.DichVu = m.MoTa
FROM dbo.NhaTuVan n
JOIN @MoTa m ON m.FullName = LTRIM(RTRIM(n.FullName))
WHERE ISNULL(n.LanguageId, 1) = 1
  AND NULLIF(LTRIM(RTRIM(n.DichVu)), N'') IS NOT NULL
  AND n.DichVu NOT LIKE N'%[^0-9; ]%';
PRINT N'Số chuyên gia được khôi phục mô tả: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

/* Dòng còn lại chỉ chứa mã (không có mô tả gốc) -> để trống ô mô tả */
UPDATE dbo.NhaTuVan SET DichVu = NULL
WHERE NULLIF(LTRIM(RTRIM(DichVu)), N'') IS NOT NULL
  AND DichVu NOT LIKE N'%[^0-9; ]%';
PRINT N'Số dòng chỉ có mã, đã để trống mô tả: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

COMMIT;
GO

/* Kiểm tra */
SELECT n.TuVanId, n.LanguageId, n.StatusId, n.FullName,
       DichVuDaChon = (SELECT STRING_AGG(d.TenDichVu, N', ') FROM dbo.NhaTuVanDichVu d WHERE d.TuVanId = COALESCE(n.OriginalId, n.TuVanId)),
       MoTa = LEFT(n.DichVu, 80)
FROM dbo.NhaTuVan n
ORDER BY n.LanguageId, n.TuVanId;
GO

/* ======================================================================
   PHẦN 2 – L19 mô tả ngắn cho 10 tài sản trí tuệ
   (nguồn: l19-mo-ta-ngan-tai-san-tri-tue.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 2 – L19 mô tả ngắn cho 10 tài sản trí tuệ ########';
GO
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
GO

/* ======================================================================
   PHẦN 3 – L21 bỏ lời hứa "xác thực chứng nhận" ở trang /ocop
   (nguồn: sua-loi-hua-chung-nhan-ocop.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 3 – L21 bỏ lời hứa "xác thực chứng nhận" ở trang /ocop ########';
GO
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

/* ======================================================================
   PHẦN 4 – Email admin và hạn phản hồi (SLA) các bước giao dịch
   (nguồn: them-tham-so-email-admin-va-han-phan-hoi.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 4 – Email admin và hạn phản hồi (SLA) các bước giao dịch ########';
GO
/*
  Thông báo admin và hạn phản hồi (SLA) các bước giao dịch.
    - WORKFLOW_ADMIN_EMAILS: email admin nhận bản sao thông báo các bước giao dịch, cách nhau bằng dấu ;
      Để trống thì không gửi (mặc định).
    - WORKFLOW_SLA_ENABLED: bật/tắt hạn phản hồi (true/false). Mặc định false (tắt).
    - WORKFLOW_SLA_HOURS: hạn phản hồi từng bước, dạng "bước:giờ" cách nhau bằng dấu ;  ví dụ 2:48;3:120;6:72
      Bước không ghi thì không có hạn. Để trống thì không hiện hạn, không nhắc (mặc định).
    - Chữ hiển thị hạn phản hồi trên trang hồ sơ (tiếng Việt, tiếng Anh).
  Chạy lại nhiều lần không sao (không ghi đè giá trị đã nhập trên CMS).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-email-admin-va-han-phan-hoi.sql -o ket-qua.txt
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_ADMIN_EMAILS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_ADMIN_EMAILS', N'',
            N'Email admin nhận bản sao thông báo các bước giao dịch và nhắc quá hạn, cách nhau bằng dấu ;. Để trống thì không gửi',
            0, 1, 'NOTIFICATION', 1, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_ENABLED')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_ENABLED', N'false',
            N'Bật hạn phản hồi các bước giao dịch (true/false): hiện hạn trên hồ sơ, nhắc email khi quá hạn. Hạn từng bước ở WORKFLOW_SLA_HOURS',
            0, 1, 'NOTIFICATION', 1, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_HOURS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_HOURS', N'',
            N'Hạn phản hồi từng bước, dạng bước:giờ cách nhau bằng dấu ; (ví dụ 2:48;3:120;6:72). Bước không ghi thì không có hạn. Chỉ dùng khi WORKFLOW_SLA_ENABLED = true',
            0, 1, 'NOTIFICATION', 1, 0);

MERGE dbo.UiTranslations AS t
USING (VALUES
    (N'proj.nav.slaDue',     N'Hạn phản hồi bước {0}: {1}',                 N'Step {0} response due: {1}'),
    (N'proj.nav.slaOverdue', N'Quá hạn',                                     N'Overdue'),
    (N'proj.nav.slaHint',    N'Hạn {0} giờ, tính từ lần chuyển bước {1}',    N'{0}-hour limit, counted from the last step change at {1}')
) AS s ([Key], Vi, En)
ON t.[Key] = s.[Key]
WHEN NOT MATCHED THEN INSERT ([Key], Vi, En, Creator) VALUES (s.[Key], s.Vi, s.En, 'sla-seed');

SELECT Name, Val FROM dbo.SYS_PARAMETERS WHERE Name IN ('WORKFLOW_ADMIN_EMAILS', 'WORKFLOW_SLA_ENABLED', 'WORKFLOW_SLA_HOURS');
SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] LIKE N'proj.nav.sla%';
GO

/* ======================================================================
   PHẦN 5 – H02 đơn đặt mua: lịch sử, khiếu nại / đổi trả
   (nguồn: them-lich-su-va-khieu-nai-don-dat-mua.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 5 – H02 đơn đặt mua: lịch sử, khiếu nại / đổi trả ########';
GO
/*
  H02: đơn đặt mua / quan tâm (OCOP, thiết bị mua trực tiếp) – lịch sử thao tác và khiếu nại / đổi trả.
    1. Bảng OcopOrderHistories: mỗi lần tạo, xác nhận, hoàn tất, hủy (kèm lý do), cập nhật giá trị - thanh toán,
       khiếu nại, phản hồi đều ghi một dòng (ai, vai trò, lúc nào, trạng thái trước/sau).
    2. Bảng OcopOrderComplaints: khiếu nại / yêu cầu đổi trả của người mua; nhà cung ứng hoặc quản trị Sàn phản hồi, đóng.
    3. Ghi bù lịch sử cho đơn đã có (dòng "Người mua gửi yêu cầu" theo ngày tạo, dòng trạng thái hiện tại theo ngày sửa).
  Chạy lại nhiều lần không sao. Phải chạy TRƯỚC khi chép bản ứng dụng mới (bản mới đọc 2 bảng này).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-lich-su-va-khieu-nai-don-dat-mua.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.OcopOrderHistories', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OcopOrderHistories (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OcopOrderHistories PRIMARY KEY,
        OrderId       INT NOT NULL,
        HanhDong      NVARCHAR(100) NOT NULL,
        TuTrangThai   INT NULL,
        DenTrangThai  INT NULL,
        NoiDung       NVARCHAR(2000) NULL,
        NguoiThucHien INT NULL,
        VaiTro        NVARCHAR(50) NULL,
        NgayTao       DATETIME2 NOT NULL CONSTRAINT DF_OcopOrderHistories_NgayTao DEFAULT (GETDATE())
    );
    CREATE INDEX IX_OcopOrderHistories_OrderId ON dbo.OcopOrderHistories (OrderId, NgayTao);
    PRINT N'Đã tạo bảng OcopOrderHistories.';
END
GO

IF OBJECT_ID('dbo.OcopOrderComplaints', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OcopOrderComplaints (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OcopOrderComplaints PRIMARY KEY,
        OrderId       INT NOT NULL,
        Loai          INT NOT NULL CONSTRAINT DF_OcopOrderComplaints_Loai DEFAULT (1),      -- 1 Khiếu nại, 2 Đổi trả
        NoiDung       NVARCHAR(2000) NOT NULL,
        TrangThai     INT NOT NULL CONSTRAINT DF_OcopOrderComplaints_TrangThai DEFAULT (1), -- 1 Chờ xử lý, 2 Đã phản hồi, 3 Đã đóng
        PhanHoi       NVARCHAR(2000) NULL,
        NguoiPhanHoi  INT NULL,
        VaiTroPhanHoi NVARCHAR(50) NULL,
        NgayPhanHoi   DATETIME2 NULL,
        NguoiTao      INT NOT NULL,
        NgayTao       DATETIME2 NOT NULL CONSTRAINT DF_OcopOrderComplaints_NgayTao DEFAULT (GETDATE()),
        NgayDong      DATETIME2 NULL
    );
    CREATE INDEX IX_OcopOrderComplaints_OrderId ON dbo.OcopOrderComplaints (OrderId, TrangThai);
    PRINT N'Đã tạo bảng OcopOrderComplaints.';
END
GO

/* Ghi bù lịch sử cho đơn chưa có dòng lịch sử nào */
INSERT INTO dbo.OcopOrderHistories (OrderId, HanhDong, TuTrangThai, DenTrangThai, NoiDung, NguoiThucHien, VaiTro, NgayTao)
SELECT o.Id, N'Người mua gửi yêu cầu', NULL, 1, N'Số lượng ' + CAST(o.SoLuong AS NVARCHAR(10)) + N' (ghi bù từ dữ liệu cũ)', o.NguoiTao, N'Người mua', o.NgayTao
FROM dbo.OcopOrderRequests o
WHERE NOT EXISTS (SELECT 1 FROM dbo.OcopOrderHistories h WHERE h.OrderId = o.Id);
PRINT N'Số đơn ghi bù dòng tạo: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

INSERT INTO dbo.OcopOrderHistories (OrderId, HanhDong, TuTrangThai, DenTrangThai, NoiDung, NguoiThucHien, VaiTro, NgayTao)
SELECT o.Id,
       CASE o.StatusId WHEN 2 THEN N'Xác nhận đơn' WHEN 3 THEN N'Hoàn tất đơn' ELSE N'Hủy đơn' END,
       NULL, o.StatusId, N'Ghi bù từ dữ liệu cũ (không rõ chi tiết từng bước)', o.NguoiSua,
       CASE WHEN o.NguoiSua = o.NguoiTao THEN N'Người mua' ELSE N'Nhà cung ứng' END,
       ISNULL(o.NgaySua, o.NgayTao)
FROM dbo.OcopOrderRequests o
WHERE o.StatusId IN (2, 3, 4)
  AND NOT EXISTS (SELECT 1 FROM dbo.OcopOrderHistories h WHERE h.OrderId = o.Id AND h.DenTrangThai = o.StatusId);
PRINT N'Số đơn ghi bù dòng trạng thái hiện tại: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
GO

SELECT (SELECT COUNT(*) FROM dbo.OcopOrderRequests) AS SoDon,
       (SELECT COUNT(*) FROM dbo.OcopOrderHistories) AS SoDongLichSu,
       (SELECT COUNT(*) FROM dbo.OcopOrderComplaints) AS SoKhieuNai;
GO

/* ======================================================================
   PHẦN 6 – H03 thời hạn lưu hội thoại trợ lý AI
   (nguồn: them-tham-so-luu-hoi-thoai-ai.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 6 – H03 thời hạn lưu hội thoại trợ lý AI ########';
GO
/*
  H03: thời hạn lưu hội thoại trợ lý AI.
    - AI_CHAT_RETENTION_DAYS: số ngày lưu hội thoại; quá hạn hệ thống tự xóa cả phiên và tin nhắn (6 giờ quét một lần).
      0 = không tự xóa (mặc định). Trung tâm chốt số ngày rồi sửa giá trị trên CMS (Tham số hệ thống).
    - Phiếu liên hệ người dùng để lại trong khung chat (mục Góp ý) không bị xóa theo tham số này.
  Chạy lại nhiều lần không sao (không ghi đè giá trị đã nhập trên CMS).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-luu-hoi-thoai-ai.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_RETENTION_DAYS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('AI_CHAT_RETENTION_DAYS', N'0',
            N'Số ngày lưu hội thoại trợ lý AI, quá hạn tự xóa. 0 = không tự xóa. Phiếu liên hệ (Góp ý) không bị xóa',
            0, 1, 'BAO MAT', 1, 0);

SELECT Name, Val, Domain FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_RETENTION_DAYS';
SELECT COUNT(*) AS SoPhienAI, MIN(ISNULL(LastMessageAt, CreatedAt)) AS CuNhat FROM dbo.AiChatSessions;
GO
