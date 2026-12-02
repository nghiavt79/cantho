# Kết quả sửa lỗi P1 theo phản hồi sau đào tạo (02/12/2026)

Phạm vi: sửa code, chạy thử trên máy local (CSDL `TechExchangeNew` local), đóng gói cập nhật cho mekongx.vn.
Gói: `D:\2026\CanTho\deploy-mekongx-2026-12-02.zip` – **chưa chép lên máy chủ.**

## 1. Kết quả từng mục

| Mã | Đã làm | Kiểm trên local |
|---|---|---|
| L03 | Tắt phân biệt dấu chỉ mục toàn văn, điền cột không dấu (đ→d), trigger tự điền cho dữ liệu mới – `sql\1-sua-tim-kiem-khong-dau.sql` | Đạt: gao = gạo = 221; may say = máy sấy = 191; xu ly nuoc thai = xử lý nước thải = 169 (trước: 1/221, 10/185, 0/97) |
| L08 | Trang chủ chỉ hiện số đếm thật: Công nghệ-thiết bị-TSTT, Sản phẩm OCOP, Chuyên gia tư vấn, Nhà cung ứng (bỏ số "sàn" và ô trùng) | Đạt: 4.314 / 20 / 11 / 76 trên local |
| L04 | Trang "Chính sách bảo vệ dữ liệu cá nhân" (bản **dự thảo**) – `sql\2-them-chinh-sach-du-lieu-ca-nhan.sql`; /Home/Privacy chuyển tới trang này | Đạt: trang mở được, liên kết ở chân trang, form đăng ký, form liên hệ |
| L05 | Liên kết điều khoản ở ô đồng ý; thêm câu kiểm tra (phép tính) cho cả trang đăng ký và hộp đăng ký nhanh | Đạt: câu sai/thiếu bị chặn, câu đúng đi tiếp |
| L06 | Form liên hệ thêm ô đồng ý xử lý dữ liệu, kiểm cả phía máy chủ | Đạt: không tích ô thì không gửi được |
| L13 | Sinh tự động /robots.txt và /sitemap.xml | Đạt: sitemap 4.482 đường dẫn, mẫu thử trả 200 |
| L16 | Sản phẩm 0 đánh giá hiện sao xám; chữ gợi ý và hộp báo cáo vi phạm có dấu (bản EN có tiếng Anh) | Đạt |
| L21 | Đổi nhãn "Đã xác thực nguồn gốc" → "Thông tin truy xuất nguồn gốc"; bỏ lời hứa "ngày đóng gói" – `sql\3-sua-nhan-ocop-xac-thuc.sql` | Đạt |
| L22 | Chân trang hiện cơ quan chủ quản, đơn vị quản lý, người chịu trách nhiệm, giấy phép (sửa trong CMS > Tham số, nhóm GIAO DIEN) | Đạt (2 dòng đầu đã điền sẵn, 2 dòng sau chờ thông tin) |
| L17 | Bảng giá nhiều gói (vd MISA eShop): trên điện thoại mỗi gói thành một thẻ (tên gói, mô tả, giá); máy tính giữ dạng bảng | Đạt (giả lập màn hình 375px) |
| L18 | Trang tin, diễn đàn ghi ngày theo ngày/tháng/năm (trước là tháng/ngày/năm) | Đạt: /tin-su-kien ghi 18/07/2026 |
| K03 | Tên tab cho Giới thiệu, Quy định chung, Tìm đối tác | Đạt |
| L01, L02 | `sql\4-an-du-lieu-thu-van-hanh.sql`: nhóm chắc chắn thử (VHT, vận hành thử, vht_*) ẩn khi đặt `@ThucHien = 1`, có sao lưu; nhóm nghi ngờ chỉ liệt kê | Đã thử đường ẩn bằng dữ liệu giả rồi xóa. CSDL local không có dữ liệu VHT → phải chạy trên máy chủ |
| L14 | `sql\6-tra-ve-ocop-chua-co-anh.sql`: OCOP đang xuất bản chưa có ảnh chuyển sang "Trả về" (cả bản tiếng Anh), có sao lưu; bổ sung ảnh xong thì xuất bản lại | Thử trong giao dịch rồi hoàn tác: 8 sản phẩm + 8 bản tiếng Anh |
| L07, L14, L15 | `sql\5-danh-sach-ra-soat-du-lieu.sql` xuất danh sách cho Trung tâm rà | Local: 34 NCC còn quận/huyện, 8 OCOP thiếu ảnh, 11 chuyên gia thiếu mục kinh nghiệm |
| K05 | Không sửa code (code đã tắt tiêu đề Server); phần IIS chỉnh trên máy chủ – bước 8 | — |
| H05 | Chức năng có sẵn, bật trên máy chủ – bước 9 | — |

Bản Release trong gói đã chạy thử trên local: /health, tìm kiếm, trang chủ, chân trang, /Home/Privacy, robots, sitemap, câu kiểm tra đăng ký đều đạt.

## 2. Việc cần Trung tâm/pháp chế

1. Duyệt câu chữ trang chính sách dữ liệu cá nhân (dự thảo trong script, chưa ghi số hiệu văn bản luật; sau khi lên có thể sửa ở CMS > Menu). Bản tiếng Anh của trang tạm hiện nội dung tiếng Việt vì chưa có bản dịch.
2. Xác nhận cơ quan chủ quản ("Sở Khoa học và Công nghệ thành phố Cần Thơ"), cho tên người chịu trách nhiệm nội dung, số giấy phép nếu có.
3. Xác nhận danh sách nhóm nghi ngờ (L02) và danh sách L07/L14/L15 sau khi chạy trên máy chủ.

## 3. Gói cập nhật và các bước trên máy chủ

Trong gói: `app\TechExchangeApp.dll`, `app\wwwroot\css\home-redesign.css`, `app\wwwroot\css\site.css`, `app\wwwroot\js\auth-modals.js`, `app\wwwroot\js\site.js`, 6 script `sql\1-…` đến `sql\6-…` đánh số theo thứ tự chạy, `HUONG_DAN.txt` (lệnh chi tiết, kiểm tra, quay lại bản cũ). Máy chủ phải đang chạy gói 01/12; không đổi `appsettings.json`.

1. Sao lưu CSDL và 5 tệp sẽ thay.
2. Dừng app pool.
3. Chạy script 1, 2, 3 (đều có `-f 65001 -I`). Script 1 dựng lại chỉ mục chạy nền vài phút; chờ `PopulateStatus = 0`.
4. Chép đè 5 tệp.
5. Chạy lại app pool.
6. Script 4: chạy lần đầu (`@ThucHien = 0`) để xem danh sách; nhóm A đúng thì đặt `@ThucHien = 1` chạy lại. Nhóm B chờ Trung tâm xác nhận.
7. Script 5 xuất `danh-sach-ra-soat.txt` gửi Trung tâm; sau đó script 6 (xem trước, đúng thì `@ThucHien = 1`) tạm ẩn OCOP chưa có ảnh.
8. (Tùy chọn, K05) Thêm vào `<system.webServer>` của `web.config` (sao lưu trước; IIS cũ báo 500 thì bỏ dòng `<security>`):
   ```xml
   <security><requestFiltering removeServerHeader="true" /></security>
   <httpProtocol><customHeaders><remove name="X-Powered-By" /></customHeaders></httpProtocol>
   ```
9. (Tùy chọn, H05) Thử gửi thư OTP được, rồi đặt `CMS_MFA_ENABLED = 1`.
10. Nghiệm thu theo cột "Cách nghiệm thu" trong bảng của khách, điền kết quả.

## 4. Việc còn lại của bên mình

**Đưa lên sàn (P1, hạn 07/12/2026)**
- Chép gói 02/12 lên mekongx, chạy script 1–3; script 4 ẩn dữ liệu thử (L01, L02); script 5 xuất danh sách gửi Trung tâm (nhóm nghi ngờ L02, L07, L14, L15); script 6 tạm ẩn OCOP chưa có ảnh (L14).
- Ẩn phiên bản IIS (K05), bật xác thực hai lớp CMS (H05), khai báo Google Search Console (L13).
- Sau khi lên sàn: chuyển trạng thái trong bảng của khách sang "Chờ nghiệm thu"; push và gộp code vào master.

**P1 chưa làm**
- L10 – biểu tượng "Đã kết nối EMC": hỏi MobiFone/Trung tâm sàn đã đăng ký giám sát EMC chưa, rồi giữ hoặc gỡ (mã theo dõi nằm trong `_Layout.cshtml`).
- Văn bản trả lời câu cần chốt phần đội web: H01, H02, H03, H06, H07, H08, H18 (hạn 08/12/2026). H05 mới có ghi chú trong bảng, chưa thành văn bản.

**P2/P3 (sau ra mắt)**
- Sửa code: L11 (tin tìm mua tự hết hạn – bảng đã có cột `HanTiepNhan`), K01 (nén ảnh, tải khi cuộn tới), K02 (thẻ chia sẻ Zalo/Facebook), K04 (một H1), K05 phần siết CSP, H14 (trường hồ sơ công nghệ).
- Khác: L12 (thử 10 câu Trợ lý AI); trả lời H04, H11, H16, H17, H19; L19, L20 làm cùng Trung tâm.

**Không thuộc bên mình:** Trung tâm soạn FAQ (L09), quy chế (L23), sửa địa chỉ/ảnh/hồ sơ chuyên gia; pháp chế trả lời PL01–PL05.
