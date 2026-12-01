/*
  L04, L05, L22 (phản hồi đào tạo 01/12/2026)
  1. Tạo trang "Chính sách bảo vệ dữ liệu cá nhân" (Menu, nhóm Giới thiệu, site 1) — DỰ THẢO,
     Trung tâm/pháp chế duyệt câu chữ trước khi đưa lên máy chủ; sửa sau trong CMS > Menu.
  2. Gán PRIVACY_POLICY_URL = đường dẫn trang → ô đồng ý ở đăng ký/liên hệ có liên kết.
  3. Thêm tham số thông tin chủ quản cho chân trang (để trống thì không hiện dòng đó).
  Chạy lại nhiều lần không sao. Chạy: sqlcmd -S <server> -d <db> -f 65001 -i them-chinh-sach-du-lieu-ca-nhan.sql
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

SELECT Name, Val FROM dbo.SYS_PARAMETERS
WHERE Name IN ('PRIVACY_POLICY_URL','FOOTER_CO_QUAN_CHU_QUAN','FOOTER_DON_VI_QUAN_LY','FOOTER_NGUOI_CHIU_TRACH_NHIEM','FOOTER_GIAY_PHEP');
