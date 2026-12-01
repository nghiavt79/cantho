# Kết quả Đợt 1 – sửa code P1 (02/12/2026)

Phạm vi: sửa code và chạy thử trên máy local (CSDL `TechExchangeNew` local). **Chưa đưa lên mekongx.vn.**

## 1. Kết quả từng mục

| Mã | Đã làm | Kiểm trên local |
|---|---|---|
| L03 | Tắt phân biệt dấu chỉ mục toàn văn, điền cột không dấu (đ→d), trigger tự điền cho dữ liệu mới – `Scripts/sua-tim-kiem-khong-dau.sql` | Đạt: gao = gạo = 221; may say = máy sấy = 191; xu ly nuoc thai = xử lý nước thải = 169 (trước: 1/221, 10/185, 0/97) |
| L08 | Trang chủ chỉ hiện số đếm thật: Công nghệ-thiết bị-TSTT, Sản phẩm OCOP, Chuyên gia tư vấn, Nhà cung ứng (bỏ số "sàn" và ô trùng) | Đạt: 4.314 / 20 / 11 / 76 trên local |
| L04 | Trang "Chính sách bảo vệ dữ liệu cá nhân" (bản **dự thảo**) – `Scripts/them-chinh-sach-du-lieu-ca-nhan.sql`; /Home/Privacy chuyển tới trang này | Đạt: trang mở được, liên kết ở chân trang, form đăng ký, form liên hệ |
| L05 | Liên kết điều khoản ở ô đồng ý; thêm câu kiểm tra (phép tính) cho cả trang đăng ký và hộp đăng ký nhanh | Đạt: câu sai/thiếu bị chặn, câu đúng đi tiếp |
| L06 | Form liên hệ thêm ô đồng ý xử lý dữ liệu, kiểm cả phía máy chủ | Đạt: không tích ô thì không gửi được |
| L13 | Sinh tự động /robots.txt và /sitemap.xml | Đạt: sitemap 4.482 đường dẫn, mẫu thử trả 200 |
| L16 | Sản phẩm 0 đánh giá hiện sao xám; chữ gợi ý và hộp báo cáo vi phạm có dấu (bản EN có tiếng Anh) | Đạt |
| L21 | Đổi nhãn "Đã xác thực nguồn gốc" → "Thông tin truy xuất nguồn gốc"; bỏ lời hứa "ngày đóng gói" – `Scripts/sua-nhan-ocop-xac-thuc.sql` | Đạt |
| L22 | Chân trang hiện cơ quan chủ quản, đơn vị quản lý, người chịu trách nhiệm, giấy phép (sửa trong CMS > Tham số, nhóm GIAO DIEN) | Đạt (2 dòng đầu đã điền sẵn, 2 dòng sau chờ thông tin) |
| K03 | Tên tab cho Giới thiệu, Quy định chung, Tìm đối tác | Đạt |
| L01, L02 | `Scripts/an-du-lieu-thu-van-hanh.sql`: nhóm chắc chắn thử (VHT, vận hành thử, vht_*) ẩn khi đặt `@ThucHien = 1`, có sao lưu; nhóm nghi ngờ chỉ liệt kê | Đã thử đường ẩn bằng dữ liệu giả rồi xóa. CSDL local không có dữ liệu VHT → phải chạy trên máy chủ |
| L07, L14, L15 | `Scripts/danh-sach-ra-soat-du-lieu.sql` xuất danh sách cho Trung tâm rà | Local: 34 NCC còn quận/huyện, 8 OCOP thiếu ảnh, 11 chuyên gia thiếu mục kinh nghiệm |
| K05 | Không sửa code (code đã tắt tiêu đề Server); phần IIS chỉnh trên máy chủ – xem mục 3 | — |
| H05 | Chức năng có sẵn, bật trên máy chủ – xem mục 3 | — |

## 2. Việc cần Trung tâm/pháp chế trước khi đưa lên

1. Duyệt câu chữ trang chính sách dữ liệu cá nhân (dự thảo trong script, chưa ghi số hiệu văn bản luật; sau khi lên có thể sửa ở CMS > Menu). Bản tiếng Anh của trang tạm hiện nội dung tiếng Việt vì chưa có bản dịch.
2. Xác nhận cơ quan chủ quản ("Sở Khoa học và Công nghệ thành phố Cần Thơ"), cho tên người chịu trách nhiệm nội dung, số giấy phép nếu có.
3. Xác nhận danh sách nhóm nghi ngờ (L02) và danh sách L07/L14/L15 sau khi chạy trên máy chủ.

## 3. Các bước trên máy chủ (Đợt 2)

Gói đã đóng: `D:\2026\CanTho\deploy-mekongx-2026-12-02.zip` (TechExchangeApp.dll + 3 tệp wwwroot + 5 script đánh số theo thứ tự chạy + HUONG_DAN.txt chi tiết). Bản Release trong gói đã chạy thử trên local: /health, tìm kiếm, trang chủ, chân trang, robots, sitemap đều đạt. **Chưa chép lên máy chủ.**

1. Sao lưu CSDL.
2. Chép các tệp đã đổi (TechExchangeApp.dll và các view/css/js trong danh sách commit).
3. Chạy script (đều có `-f 65001`):
   1. `sua-tim-kiem-khong-dau.sql` – dựng lại chỉ mục chạy nền vài phút; chờ `PopulateStatus = 0`.
   2. `them-chinh-sach-du-lieu-ca-nhan.sql`
   3. `sua-nhan-ocop-xac-thuc.sql`
   4. `an-du-lieu-thu-van-hanh.sql` – chạy lần 1 với `@ThucHien = 0` để xem danh sách, đúng thì đặt `@ThucHien = 1` chạy lại.
   5. `danh-sach-ra-soat-du-lieu.sql -s "|" -W -o danh-sach-ra-soat.txt` gửi Trung tâm.
4. Khởi động lại ứng dụng (bản dịch giao diện, trang chủ được giữ trong bộ nhớ).
5. K05 – trong `web.config` trên máy chủ, thêm vào `<system.webServer>`:
   ```xml
   <security><requestFiltering removeServerHeader="true" /></security>
   <httpProtocol><customHeaders><remove name="X-Powered-By" /></customHeaders></httpProtocol>
   ```
6. H05 – thử gửi thư OTP được, rồi đặt `CMS_MFA_ENABLED = 1`.
7. Nghiệm thu theo cột "Cách nghiệm thu" trong bảng của khách, điền kết quả.
