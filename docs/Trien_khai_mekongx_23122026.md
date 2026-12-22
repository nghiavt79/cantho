# Cập nhật mekongx.vn – 23/12/2026

Xử lý 2 ý khách gửi ngày 22/12/2026 (`Yeucauchinhsua_20261222.docx`).
Trạng thái: **đã chạy trên mekongx.vn** (gói 23/12 và gói bổ sung 23b). Code: `master` tại `1a18f2f`, gồm `efae135` và `1a18f2f`, đã push GitHub. Người dùng đã trả lời khách.

## 1. Yêu cầu của khách và kết quả

| Yêu cầu | Kết quả |
|---|---|
| Hồ sơ ở bước 6 mà ô "Đã hoàn thành" vẫn là 0 | **Đang đếm đúng, không sửa.** Ô này chỉ tăng 1 khi hồ sơ xong tất cả các bước. Bước Ký hợp đồng chỉ xong khi cả hai bên đã ký; lúc đó số của cả bên mua và bên bán cùng tăng. |
| Doanh nghiệp được ký bằng mã qua Email/SMS, ngoài USB Token | **Đã làm.** Tài khoản doanh nghiệp có mục "Chọn cách ký": USB Token hoặc mã OTP qua Email/SMS. Tài khoản cá nhân vẫn ký OTP như cũ. Hai bên có thể ký khác cách. |

## 2. Các thay đổi

**Màn hình ký (Bước 7)**
- Thêm mục "Chọn cách ký" cho doanh nghiệp, mặc định là USB Token.
- Bỏ câu "sau khi cả 2 bên ký số"; ô xác nhận đổi thành "đồng ý với nội dung hợp đồng"; mô tả bước đổi thành "ký điện tử"; thông báo cuối là "Hợp đồng đã được ký đầy đủ!".
- Sửa lỗi mở lại bước ký lần thứ hai trong cùng trang thì chọn cách ký và chọn SMS không có tác dụng (`1a18f2f`). Nguyên nhân: script của bước khai báo lại `const`/`let` nên không chạy; đã đổi sang `var`. Script trong các file `_StepN.cshtml` nạp lại nhiều lần thì phải dùng `var` ở cấp ngoài cùng.

**File PDF đã ký**
- Một bên ký USB Token trước, bên kia ký OTP sau: trước đây file bị ghi lại toàn bộ, làm hỏng chữ ký số. Nay khung OTP được nối thêm dưới dạng chú thích, chữ ký số vẫn hợp lệ.
- Khung chữ ký OTP và USB Token dùng chung một cách vẽ, tự cao thêm theo tên người ký (tối đa 4 dòng), không còn cắt chữ và không đè lên tên người đại diện.
- Khung OTP ghi "Mã OTP qua Email/SMS" (trước đây luôn ghi "gửi qua email").
- Mẫu hợp đồng nới khoảng trống chỗ ký từ 70px lên 120px. Hợp đồng soạn trước đó giữ khoảng trống cũ, tên dài thì chữ nhỏ lại.

**Hướng dẫn CMS:** cập nhật mục "Ký bằng mã OTP".

File: `Views/Project/Steps/_Step7.cshtml`, `Views/Signing/Index.cshtml`, `Services/PdfSigningService.cs`, `Services/ContractSigningService.cs`, `Areas/Cms/Views/HuongDanCms/Index.cshtml`, `wwwroot/templates/contract_chuyen_giao_cong_nghe.html`.

## 3. Gói triển khai

Để ở thư mục gốc repo, không đưa vào git. Không có script CSDL, không đổi `web.config`, `appsettings.json`.

| Gói | Nội dung | Build từ |
|---|---|---|
| `deploy-mekongx-2026-12-23.zip` | `TechExchangeApp.dll`, mẫu hợp đồng `contract_chuyen_giao_cong_nghe.html` | `efae135` |
| `deploy-mekongx-2026-12-23b.zip` | `TechExchangeApp.dll` | `1a18f2f` |

## 4. Đã kiểm tra

**Trên máy local** (bản sao CSDL, email và SMS giả lập)
- Hai tài khoản doanh nghiệp ký OTP, một bên nhận mã qua Email, một bên qua SMS: ký xong, tạo được PDF.
- Hồ sơ đủ các bước thì ô "Đã hoàn thành" của bên mua tăng từ 1 lên 2.
- 5 tổ hợp USB Token/OTP trên mẫu hợp đồng thật: chữ ký số đều hợp lệ (dùng chứng thư tự tạo).

**Trên mekongx.vn** (tài khoản quản trị, chỉ xem)
- `/health` Healthy, các trang chính mở được, mẫu hợp đồng đúng bản mới.
- Hồ sơ chờ ký hiện đúng cách ký của từng bên; mở lại bước ký nhiều lần không lỗi.

## 5. Còn phải làm

- [ ] Ký thử OTP thật trên mekongx, cả Email và SMS, bằng tài khoản doanh nghiệp.
- [ ] Ký thử một hợp đồng: một bên USB Token thật trước, bên kia OTP sau; mở PDF bằng Adobe Reader xem chữ ký số còn hợp lệ.
