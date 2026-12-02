/*
  CẬP NHẬT DỮ LIỆU MEKONGX.VN THEO PHẢN HỒI SAU ĐÀO TẠO 01/12/2026 – GỘP 1 SCRIPT
  Phần 1: L03 tìm kiếm không dấu            (luôn chạy, chạy lại được)
  Phần 2: L04/L05/L22/L10 trang chính sách, chân trang, mã EMC (luôn chạy, chạy lại được)
  Phần 3: L21 đổi nhãn OCOP                  (luôn chạy, chạy lại được)
  Phần 4: L07/L14/L15 danh sách rà soát      (chỉ đọc)
  Phần 5: L01/L02 ẩn dữ liệu thử             (chỉ liệt kê khi ThucHien = 0; ẩn + sao lưu khi = 1)
  Phần 6: L14 trả về OCOP chưa có ảnh        (chỉ liệt kê khi ThucHien = 0; trả về + sao lưu khi = 1)

  CÁCH CHẠY (bắt buộc -f 65001 -I):
    Lần 1 – xem trước (ThucHien = 0, như file gốc):
      sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -s "|" -W -i cap-nhat-phan-hoi-dao-tao.sql -o ket-qua-lan-1.txt
      -> Phần 1–3 được áp dụng; xem danh sách phần 4, 5, 6 trong ket-qua-lan-1.txt.
    Lần 2 – thực hiện: sửa dòng "SELECT CAST(0 AS BIT) AS ThucHien" bên dưới thành 1, chạy lại với -o ket-qua-lan-2.txt.
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện, tham số được giữ trong bộ nhớ).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
GO
IF OBJECT_ID('tempdb..#CauHinh') IS NOT NULL DROP TABLE #CauHinh;
SELECT CAST(0 AS BIT) AS ThucHien INTO #CauHinh;   -- <== 0 = xem trước, 1 = thực hiện phần 5, 6
GO

/* ======================================================================
   PHẦN 1 – L03 tìm kiếm không dấu
   (nguồn: sua-tim-kiem-khong-dau.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 1 – L03 tìm kiếm không dấu ########';
GO
/*
  L03 (phản hồi đào tạo 01/12/2026): tìm không dấu gần như không ra kết quả.
  Nguyên nhân: catalog toàn văn FTC_SearchIndex bật phân biệt dấu; cột RemovedUnicode trống.
  Sửa:
    1. Tắt phân biệt dấu của catalog (gõ "gao" khớp "gạo", "may say" khớp "máy sấy").
    2. Cột RemovedUnicode = Title + Description + Contents với đ/Đ đổi thành d/D
       (chữ đ không phải dấu nên catalog không tự bỏ được: "dien" khớp "điện").
    3. Trigger tự điền RemovedUnicode cho mọi dòng thêm/sửa về sau.
  Chạy lại nhiều lần không sao.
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
GO

/* ======================================================================
   PHẦN 2 – L04, L05, L22 trang chính sách dữ liệu cá nhân, thông tin chủ quản
   (nguồn: them-chinh-sach-du-lieu-ca-nhan.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 2 – L04, L05, L22 trang chính sách dữ liệu cá nhân, thông tin chủ quản ########';
GO
/*
  L04, L05, L22 (phản hồi đào tạo 01/12/2026)
  1. Tạo trang "Chính sách bảo vệ dữ liệu cá nhân" (Menu, nhóm Giới thiệu, site 1) — DỰ THẢO,
     Trung tâm/pháp chế duyệt câu chữ trước khi đưa lên máy chủ; sửa sau trong CMS > Menu.
  2. Gán PRIVACY_POLICY_URL = đường dẫn trang → ô đồng ý ở đăng ký/liên hệ có liên kết.
  3. Thêm tham số thông tin chủ quản cho chân trang (để trống thì không hiện dòng đó).
  Chạy lại nhiều lần không sao.
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

DECLARE @slug NVARCHAR(200) = N'chinh-sach-bao-ve-du-lieu-ca-nhan';
DECLARE @id INT = (SELECT TOP 1 MenuId FROM dbo.Menu WHERE QueryString = @slug AND LanguageId = 1 AND SiteId = 1);

IF @id IS NULL
BEGIN
    INSERT INTO dbo.Menu (Title, Description, Sort, MenuPosition, StatusId, Created, Creator, ParentId, PublishedDate,
                          QueryString, NavigateUrl, ShowRight, LanguageId, SiteId, ShowHeader, ShowFooter, Domain)
    SELECT N'Chính sách bảo vệ dữ liệu cá nhân', N'', 3, '1 2 3 4 ', 1, GETDATE(), 'admin', 1, GETDATE(),
           @slug, NULL, 0, 1, 1, 0, 0, ISNULL((SELECT Domain FROM dbo.Menu WHERE MenuId = 4), N'');
    SET @id = SCOPE_IDENTITY();

    UPDATE dbo.Menu SET Description = N'
<h2>1. Phạm vi áp dụng</h2>
<p>Chính sách này áp dụng cho việc xử lý dữ liệu cá nhân của người dùng Sàn giao dịch công nghệ thành phố Cần Thơ (mekongx.vn), do Trung tâm Ứng dụng Tiến bộ Khoa học và Công nghệ thành phố Cần Thơ quản lý, theo Luật Bảo vệ dữ liệu cá nhân năm 2025 và các văn bản hướng dẫn.</p>

<h2>2. Dữ liệu cá nhân được thu thập</h2>
<ul>
<li>Khi đăng ký tài khoản: tên đăng nhập, họ tên, thư điện tử, số điện thoại.</li>
<li>Khi đăng ký nhà cung ứng, chuyên gia, đăng sản phẩm, tin tìm mua: thông tin liên hệ và thông tin hồ sơ do người dùng cung cấp.</li>
<li>Khi gửi liên hệ, đặt mua sản phẩm OCOP, gửi yêu cầu hỗ trợ: họ tên, thư điện tử, số điện thoại, địa chỉ, nội dung yêu cầu.</li>
<li>Khi trao đổi qua chat, trợ lý AI: nội dung tin nhắn.</li>
<li>Khi giao dịch, ký hợp đồng điện tử: thông tin các bên, số điện thoại nhận mã xác thực (OTP).</li>
<li>Dữ liệu kỹ thuật: địa chỉ IP, thời gian đăng nhập, cookie phiên làm việc, số liệu thống kê truy cập.</li>
</ul>

<h2>3. Mục đích xử lý</h2>
<ul>
<li>Tạo và quản lý tài khoản, xác thực người dùng.</li>
<li>Kết nối cung – cầu công nghệ, chuyển yêu cầu tới nhà cung ứng, chuyên gia liên quan.</li>
<li>Thực hiện các bước giao dịch, hợp đồng, nghiệm thu trên Sàn.</li>
<li>Trả lời liên hệ, hỗ trợ người dùng, gửi thông báo liên quan đến tài khoản và giao dịch.</li>
<li>Bảo đảm an toàn thông tin, phát hiện và ngăn chặn truy cập trái phép.</li>
<li>Thống kê, báo cáo hoạt động của Sàn (số liệu tổng hợp, không nhận diện cá nhân).</li>
</ul>

<h2>4. Thời gian lưu trữ</h2>
<p>Dữ liệu được lưu trong thời gian tài khoản còn hoạt động và thời gian cần thiết để thực hiện giao dịch, lưu hồ sơ theo quy định. Khi người dùng yêu cầu xóa tài khoản, dữ liệu được xóa hoặc ẩn danh, trừ dữ liệu pháp luật yêu cầu lưu giữ.</p>

<h2>5. Chia sẻ dữ liệu</h2>
<ul>
<li>Thông tin liên hệ được chia sẻ với bên đối tác trong giao dịch khi người dùng chủ động gửi yêu cầu, chào giá hoặc tham gia dự án.</li>
<li>Đơn vị cung cấp hạ tầng, dịch vụ tin nhắn, thư điện tử, ký số chỉ được xử lý dữ liệu trong phạm vi cung cấp dịch vụ cho Sàn.</li>
<li>Cơ quan nhà nước có thẩm quyền khi có yêu cầu theo quy định của pháp luật.</li>
</ul>
<p>Sàn không bán hoặc trao đổi dữ liệu cá nhân của người dùng cho bên thứ ba vì mục đích thương mại.</p>

<h2>6. Quyền của người dùng</h2>
<p>Người dùng có quyền được biết, đồng ý hoặc rút lại sự đồng ý, xem, chỉnh sửa, yêu cầu xóa, hạn chế xử lý dữ liệu cá nhân của mình và khiếu nại theo quy định. Người dùng tự xem và sửa thông tin tại trang Hồ sơ cá nhân; các yêu cầu khác gửi về địa chỉ liên hệ dưới đây.</p>

<h2>7. Biện pháp bảo vệ</h2>
<p>Mật khẩu được mã hóa một chiều; kết nối được mã hóa bằng HTTPS; tài khoản quản trị dùng xác thực hai lớp; thao tác quản trị được ghi nhật ký; dữ liệu được sao lưu định kỳ.</p>

<h2>8. Liên hệ</h2>
<p>Trung tâm Ứng dụng Tiến bộ Khoa học và Công nghệ thành phố Cần Thơ<br/>
Địa chỉ: 166 Nguyễn Văn Cừ, phường An Bình, thành phố Cần Thơ<br/>
Điện thoại: 0292 3907 037 – Thư điện tử: trungtamungdung@cantho.gov.vn</p>
'
    WHERE MenuId = @id;
    PRINT N'Đã tạo trang chính sách, MenuId = ' + CAST(@id AS NVARCHAR(10));
END
ELSE
    PRINT N'Trang chính sách đã có, MenuId = ' + CAST(@id AS NVARCHAR(10));

IF @id IS NOT NULL
UPDATE dbo.SYS_PARAMETERS
SET Val = N'/trang/' + @slug + N'-' + CAST(@id AS NVARCHAR(10))
WHERE Name = 'PRIVACY_POLICY_URL' AND ISNULL(Val, '') = '';

-- Thông tin chủ quản ở chân trang (L22) — nội dung do Trung tâm/pháp chế xác nhận, sửa trong CMS > Tham số hệ thống
IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'FOOTER_CO_QUAN_CHU_QUAN')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('FOOTER_CO_QUAN_CHU_QUAN', N'Sở Khoa học và Công nghệ thành phố Cần Thơ', N'Cơ quan chủ quản ghi ở chân trang; để trống thì không hiện', 0, 1, 'GIAO DIEN', 1, 0);
IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'FOOTER_DON_VI_QUAN_LY')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('FOOTER_DON_VI_QUAN_LY', N'Trung tâm Ứng dụng Tiến bộ Khoa học và Công nghệ thành phố Cần Thơ', N'Đơn vị quản lý, vận hành Sàn ghi ở chân trang; để trống thì không hiện', 0, 1, 'GIAO DIEN', 1, 0);
IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'FOOTER_NGUOI_CHIU_TRACH_NHIEM')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('FOOTER_NGUOI_CHIU_TRACH_NHIEM', N'', N'Người chịu trách nhiệm nội dung (họ tên, chức vụ) ghi ở chân trang; để trống thì không hiện', 0, 1, 'GIAO DIEN', 1, 0);
IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'FOOTER_GIAY_PHEP')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('FOOTER_GIAY_PHEP', N'', N'Số giấy phép/văn bản cho phép hoạt động (nếu có) ghi ở chân trang; để trống thì không hiện', 0, 1, 'GIAO DIEN', 1, 0);
-- L10: mã site giám sát EMC (f-emc.ngsp.gov.vn); giữ 271 như hiện nay, để trống thì không nạp EMC và không hiện biểu tượng
IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'EMC_SITE_ID')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('EMC_SITE_ID', N'271', N'Mã site giám sát EMC (Trung tâm giám sát Chính phủ số) gắn ở mọi trang; để trống thì không gửi dữ liệu EMC và không hiện biểu tượng "Đã kết nối EMC"', 0, 1, 'GIAO DIEN', 1, 0);

SELECT Name, Val FROM dbo.SYS_PARAMETERS
WHERE Name IN ('PRIVACY_POLICY_URL','FOOTER_CO_QUAN_CHU_QUAN','FOOTER_DON_VI_QUAN_LY','FOOTER_NGUOI_CHIU_TRACH_NHIEM','FOOTER_GIAY_PHEP','EMC_SITE_ID');
GO

/* ======================================================================
   PHẦN 3 – L21 đổi nhãn "Đã xác thực nguồn gốc"
   (nguồn: sua-nhan-ocop-xac-thuc.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 3 – L21 đổi nhãn "Đã xác thực nguồn gốc" ########';
GO
/*
  L21 (phản hồi đào tạo 01/12/2026): trang OCOP gắn nhãn "Đã xác thực nguồn gốc" nhưng không có căn cứ
  (không lưu người xác thực, ngày xác thực, số lô, ngày đóng gói).
  Sửa: đổi nhãn thành "Thông tin truy xuất nguồn gốc"; bỏ lời hứa "ngày đóng gói" ở phần hướng dẫn.
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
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
GO

/* ======================================================================
   PHẦN 4 – L07, L14, L15 danh sách gửi Trung tâm rà (chỉ đọc; chạy trước phần 6)
   (nguồn: danh-sach-ra-soat-du-lieu.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 4 – L07, L14, L15 danh sách gửi Trung tâm rà (chỉ đọc; chạy trước phần 6) ########';
GO
/*
  L07, L14, L15 (phản hồi đào tạo 01/12/2026): danh sách để Trung tâm rà, bổ sung. Chỉ đọc, không sửa gì.
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

PRINT N'== L07: địa chỉ còn ghi quận/huyện (OCOP, nhà cung ứng đang công khai)';
SELECT N'OCOP' AS Loai, s.ID AS Id, s.Name AS Ten, s.DiaChi
FROM dbo.SanPhamCNTB s
WHERE s.LanguageId = 1 AND s.StatusId = 3 AND s.ProductType = 4
  AND (s.DiaChi LIKE N'%quận%' OR s.DiaChi LIKE N'%huyện%' OR s.DiaChi LIKE N'%Q.%' OR s.DiaChi LIKE N'%H.%')
UNION ALL
SELECT N'Nhà cung ứng', n.CungUngId, n.FullName, n.DiaChi
FROM dbo.NhaCungUng n
WHERE n.LanguageId = 1 AND n.IsActivated = 1
  AND (n.DiaChi LIKE N'%quận%' OR n.DiaChi LIKE N'%huyện%' OR n.DiaChi LIKE N'%Q.%' OR n.DiaChi LIKE N'%H.%')
ORDER BY 1, 2;

PRINT N'== L14: sản phẩm OCOP đang công khai chưa có ảnh';
SELECT s.ID AS Id, s.Name AS Ten, s.HoTen AS DonViSanXuat
FROM dbo.SanPhamCNTB s
WHERE s.LanguageId = 1 AND s.StatusId = 3 AND s.ProductType = 4 AND ISNULL(s.QuyTrinhHinhAnh, N'') = N''
ORDER BY s.ID;

PRINT N'== L15: hồ sơ chuyên gia đang công khai – kiểm ảnh, chức vụ, cơ quan, lĩnh vực, kinh nghiệm';
SELECT t.TuVanId AS Id, t.FullName AS HoTen,
       CASE WHEN ISNULL(t.HinhDaiDien, N'') = N'' THEN N'Thiếu ảnh' ELSE N'Có ảnh (cần xem có phải chân dung)' END AS Anh,
       ISNULL(t.HocHam, N'') AS HocHam, ISNULL(t.ChucVu, N'') AS ChucVu, ISNULL(t.CoQuan, N'') AS CoQuan,
       CASE WHEN LEN(ISNULL(CAST(t.KinhNghiem AS NVARCHAR(MAX)), N'')) < 50 THEN N'Thiếu/sơ sài' ELSE N'Có' END AS KinhNghiem
FROM dbo.NhaTuVan t
WHERE t.LanguageId = 1 AND t.StatusId = 3
ORDER BY t.TuVanId;
GO

/* ======================================================================
   PHẦN 5 – L01, L02 ẩn dữ liệu thử (chỉ thực hiện khi ThucHien = 1)
   (nguồn: an-du-lieu-thu-van-hanh.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 5 – L01, L02 ẩn dữ liệu thử (chỉ thực hiện khi ThucHien = 1) ########';
GO
/*
  L01, L02 (phản hồi đào tạo 01/12/2026): ẩn dữ liệu thử vận hành đang công khai.

  Nhóm A – CHẮC CHẮN là dữ liệu thử (tên có "VHT", "vận hành thử", "dữ liệu thử" hoặc người tạo vht_*):
           ẩn khi @ThucHien = 1.
             - Tin tìm mua (ContentsYeuCau): StatusId 3 (Xuất bản) -> 1 (Nháp)
             - Sản phẩm (SanPhamCNTB):       StatusId 3 -> 1
             - Nhà cung ứng (NhaCungUng):    IsActivated 1 -> 0
             - Xóa dòng tra cứu tương ứng trong SearchIndexContents
  Nhóm B – NGHI là dữ liệu thử (nhà cung ứng "a ă â", "ABC", "test", số 0456789123; tin tìm mua "test"): CHỈ LIỆT KÊ để Trung tâm xác nhận,
           không tự ẩn (vd "QUATEST" là tên đơn vị thật).

  ThucHien = 0 (đặt ở đầu file): chỉ liệt kê, không sửa gì.
  ThucHien = 1: sao lưu vào bảng *_Backup_PhanHoi_<ngàygiờ> rồi ẩn nhóm A trong 1 giao dịch.
*/
SET QUOTED_IDENTIFIER ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ThucHien BIT = (SELECT ThucHien FROM #CauHinh);

DECLARE @YC TABLE (Id BIGINT PRIMARY KEY);
DECLARE @SP TABLE (ID INT PRIMARY KEY);
DECLARE @NCU TABLE (CungUngId INT PRIMARY KEY);

INSERT INTO @YC
SELECT Id FROM dbo.ContentsYeuCau
WHERE StatusId = 3 AND (Title LIKE N'%VHT%' OR Title LIKE N'%vận hành thử%' OR Title LIKE N'%dữ liệu thử%' OR Creator LIKE N'vht[_]%');

INSERT INTO @NCU
SELECT CungUngId FROM dbo.NhaCungUng
WHERE IsActivated = 1 AND (FullName LIKE N'%VHT%' OR FullName LIKE N'%vận hành thử%' OR FullName LIKE N'%dữ liệu thử%' OR CreatedBy LIKE N'vht[_]%');

INSERT INTO @SP
SELECT ID FROM dbo.SanPhamCNTB
WHERE StatusId = 3 AND (Name LIKE N'%VHT%' OR Name LIKE N'%vận hành thử%' OR Name LIKE N'%dữ liệu thử%');

PRINT N'== NHÓM A – sẽ ẩn khi @ThucHien = 1';
SELECT N'Tin tìm mua' AS Loai, c.Id, c.LanguageId, LEFT(c.Title, 90) AS Ten, c.Creator AS NguoiTao
FROM dbo.ContentsYeuCau c JOIN @YC x ON x.Id = c.Id
UNION ALL
SELECT N'Nhà cung ứng', n.CungUngId, n.LanguageId, LEFT(n.FullName, 90), n.CreatedBy
FROM dbo.NhaCungUng n JOIN @NCU x ON x.CungUngId = n.CungUngId
UNION ALL
SELECT N'Sản phẩm', s.ID, s.LanguageId, LEFT(s.Name, 90), NULL
FROM dbo.SanPhamCNTB s JOIN @SP x ON x.ID = s.ID
ORDER BY 1, 2;

PRINT N'== NHÓM B – nghi là dữ liệu thử, Trung tâm xác nhận trước khi ẩn';
SELECT N'Nhà cung ứng' AS Loai, n.CungUngId AS Id, n.LanguageId, LEFT(n.FullName, 90) AS Ten, n.Phone, n.CreatedBy AS NguoiTao
FROM dbo.NhaCungUng n
WHERE n.IsActivated = 1 AND n.CungUngId NOT IN (SELECT CungUngId FROM @NCU)
  AND (n.FullName LIKE N'%a ă â%' OR n.FullName LIKE N'%ABC%' OR n.FullName LIKE N'%test%' OR n.Phone LIKE N'%0456789123%')
UNION ALL
SELECT N'Tin tìm mua', c.Id, c.LanguageId, LEFT(c.Title, 90), NULL, c.Creator
FROM dbo.ContentsYeuCau c
WHERE c.StatusId = 3 AND c.Id NOT IN (SELECT Id FROM @YC) AND c.Title LIKE N'%test%'
UNION ALL
SELECT N'Sản phẩm', s.ID, s.LanguageId, LEFT(s.Name, 90), NULL, NULL
FROM dbo.SanPhamCNTB s
WHERE s.StatusId = 3 AND s.ID NOT IN (SELECT ID FROM @SP) AND s.Name LIKE N'%a ă â%'
ORDER BY 1, 2;

IF @ThucHien = 0
BEGIN
    PRINT N'ThucHien = 0: chỉ liệt kê, chưa sửa gì.';
    RETURN;
END

DECLARE @Tg NVARCHAR(20) = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
DECLARE @Sql NVARCHAR(MAX);

-- Sao lưu
SELECT * INTO #bYC FROM dbo.ContentsYeuCau WHERE Id IN (SELECT Id FROM @YC);
SELECT * INTO #bNCU FROM dbo.NhaCungUng WHERE CungUngId IN (SELECT CungUngId FROM @NCU);
SELECT * INTO #bSP FROM dbo.SanPhamCNTB WHERE ID IN (SELECT ID FROM @SP);
SELECT * INTO #bIdx FROM dbo.SearchIndexContents
WHERE (RefId IN (SELECT ID FROM @SP) AND TypeName IN (N'Công nghệ', N'Thiết bị', N'Tài sản trí tuệ', N'OCOP'))
   OR (RefId IN (SELECT CungUngId FROM @NCU) AND TypeName = N'Nhà cung ứng');

SET @Sql = N'SELECT * INTO dbo.' + QUOTENAME(N'ContentsYeuCau_Backup_PhanHoi_' + @Tg) + N' FROM #bYC;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'NhaCungUng_Backup_PhanHoi_' + @Tg) + N' FROM #bNCU;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SanPhamCNTB_Backup_PhanHoi_' + @Tg) + N' FROM #bSP;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SearchIndexContents_Backup_PhanHoi_' + @Tg) + N' FROM #bIdx;';
EXEC sp_executesql @Sql;
PRINT N'Đã sao lưu vào các bảng *_Backup_PhanHoi_' + @Tg;

BEGIN TRAN;
    UPDATE dbo.ContentsYeuCau SET StatusId = 1, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE Id IN (SELECT Id FROM @YC);
    PRINT N'Tin tìm mua đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.NhaCungUng SET IsActivated = 0, Modified = GETDATE(), Modifier = N'an-du-lieu-thu'
    WHERE CungUngId IN (SELECT CungUngId FROM @NCU);
    PRINT N'Nhà cung ứng đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    UPDATE dbo.SanPhamCNTB SET StatusId = 1, Modified = GETDATE()
    WHERE ID IN (SELECT ID FROM @SP);
    PRINT N'Sản phẩm đã ẩn: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE i FROM dbo.SearchIndexContents i JOIN #bIdx b ON b.Id = i.Id;
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
COMMIT;
GO

/* ======================================================================
   PHẦN 6 – L14 trả về OCOP chưa có ảnh (chỉ thực hiện khi ThucHien = 1)
   (nguồn: tra-ve-ocop-chua-co-anh.sql)
   ====================================================================== */
PRINT N'';
PRINT N'######## PHẦN 6 – L14 trả về OCOP chưa có ảnh (chỉ thực hiện khi ThucHien = 1) ########';
GO
/*
  L14 (phản hồi đào tạo 01/12/2026): sản phẩm OCOP thiếu ảnh hiện "NO IMAGE".
  Tạm ẩn: sản phẩm OCOP đang Xuất bản (StatusId 3) mà chưa có ảnh (QuyTrinhHinhAnh trống)
  -> chuyển sang Trả về (StatusId 4), cả bản tiếng Việt và tiếng Anh; xóa dòng tra cứu tương ứng.
  Khi bổ sung ảnh thật (được chủ thể đồng ý) thì xuất bản lại trong CMS.

  ThucHien = 0 (đặt ở đầu file): chỉ liệt kê.
  ThucHien = 1: sao lưu vào SanPhamCNTB_Backup_OcopAnh_<ngàygiờ>, SearchIndexContents_Backup_OcopAnh_<ngàygiờ>
                 rồi chuyển trạng thái trong 1 giao dịch.
*/
SET QUOTED_IDENTIFIER ON;
GO
SET NOCOUNT ON;
SET XACT_ABORT ON;
DECLARE @ThucHien BIT = (SELECT ThucHien FROM #CauHinh);

DECLARE @SP TABLE (ID INT PRIMARY KEY);
INSERT INTO @SP
SELECT ID FROM dbo.SanPhamCNTB
WHERE ProductType = 4 AND StatusId = 3 AND ISNULL(LTRIM(RTRIM(QuyTrinhHinhAnh)), N'') = N'';

PRINT N'== Sản phẩm OCOP đang xuất bản chưa có ảnh';
SELECT s.ID, s.LanguageId, s.Name AS Ten, s.HoTen AS DonViSanXuat
FROM dbo.SanPhamCNTB s JOIN @SP x ON x.ID = s.ID
ORDER BY s.LanguageId, s.ID;

IF @ThucHien = 0
BEGIN
    PRINT N'ThucHien = 0: chỉ liệt kê, chưa sửa gì.';
    RETURN;
END

DECLARE @Tg NVARCHAR(20) = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
DECLARE @Sql NVARCHAR(MAX);
SELECT * INTO #bOcopSP FROM dbo.SanPhamCNTB WHERE ID IN (SELECT ID FROM @SP);
SELECT * INTO #bOcopIdx FROM dbo.SearchIndexContents WHERE RefId IN (SELECT ID FROM @SP) AND TypeName = N'OCOP';
SET @Sql = N'SELECT * INTO dbo.' + QUOTENAME(N'SanPhamCNTB_Backup_OcopAnh_' + @Tg) + N' FROM #bOcopSP;'
         + N'SELECT * INTO dbo.' + QUOTENAME(N'SearchIndexContents_Backup_OcopAnh_' + @Tg) + N' FROM #bOcopIdx;';
EXEC sp_executesql @Sql;
PRINT N'Đã sao lưu vào các bảng *_Backup_OcopAnh_' + @Tg;

BEGIN TRAN;
    UPDATE dbo.SanPhamCNTB SET StatusId = 4, Modified = GETDATE()
    WHERE ID IN (SELECT ID FROM @SP);
    PRINT N'Sản phẩm OCOP đã chuyển Trả về: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

    DELETE i FROM dbo.SearchIndexContents i JOIN #bOcopIdx b ON b.Id = i.Id;
    PRINT N'Dòng tra cứu đã xóa: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
COMMIT;
GO

PRINT N'';
PRINT N'######## XONG ########';
SELECT ThucHien AS DaChayVoiThucHien FROM #CauHinh;
GO
