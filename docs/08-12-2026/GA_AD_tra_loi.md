# Trả lời các mục GA, AD – Bảng theo dõi lỗi mekongx V2 (08/12/2026)

| Mã | Trạng thái | Nội dung trả lời |
|---|---|---|
| GA01 | Đã xử lý | Trang Quản trị → Người dùng đã có bộ lọc **Vai trò**: Người mua / Nhà cung ứng / Chuyên gia, kèm số lượng từng nhóm. Một tài khoản có thể giữ nhiều vai trò khi được bổ sung hồ sơ nhà cung ứng hoặc chuyên gia. |
| GA03 | Phản hồi | Khi đăng ký, Sàn không thu ảnh CCCD. Việc định danh dùng email và số điện thoại (OTP). Nếu Trung tâm cần thu CCCD, đề nghị có ý kiến pháp chế về việc xử lý dữ liệu cá nhân trước khi bổ sung. |
| GA09 | Đã xử lý | Trang chi tiết chuyên gia không còn công khai điện thoại, email, địa chỉ và ngày sinh. Người xem bấm **"Liên hệ qua Sàn"** để gửi yêu cầu, Trung tâm sẽ kết nối. |
| GA11 | Phản hồi | Dự án giao dịch có trạng thái "Hoàn thành". Trang Tìm mua tự ẩn các tin đã hết hạn tiếp nhận. Từ 08/12/2026, Sàn còn gửi email nhắc khi một bước giao dịch quá hạn phản hồi. |
| GA12 | Phản hồi | Hiện Sàn hiển thị 7 bước giao dịch, từ Gửi yêu cầu đến Ký hợp đồng. Số bước có thể chỉnh trong tham số hệ thống (7, 10 hoặc 14 bước). |
| GA13 | Phản hồi | Hợp đồng được ký bằng mã OTP trên Sàn. Sàn đã tích hợp sẵn hợp đồng điện tử MobiFone (eContract) và ký số CA; hai cách này sẽ bật khi có ý kiến pháp chế và Trung tâm thống nhất. |
| GA16 | Phản hồi | Theo kết quả Trung tâm kiểm tra lại, tìm kiếm theo tên đã hoạt động đúng. |
| GA18 | Phản hồi | Sàn đã có sẵn một dự án mẫu đi đủ các bước giao dịch để minh họa. Trung tâm chọn nội dung dự án thật để đưa lên. |
| AD01 | Đã xử lý | Đã sao lưu, sau đó xóa các đơn đặt mua và phản hồi phát sinh trong đợt kiểm thử bảo mật. |
| AD02 | Đã xử lý | Đã sao lưu, sau đó khóa các tài khoản thử. Tên đăng nhập khi đăng ký nay chỉ nhận chữ không dấu, số và các ký tự `. _ - @`, không nhận dấu nháy hay ký tự HTML. |
| AD03 | Phản hồi | Sàn tự khóa tài khoản 15 phút nếu nhập sai mật khẩu 5 lần trong 5 phút, và chặn một địa chỉ mạng sau 20 lần sai. Trang Quản trị có xác thực 2 lớp bằng mã gửi qua email (tham số CMS_MFA_ENABLED); Trung tâm có thể đề nghị bật. |

## Ghi chú nội bộ (không gửi khách)
- Code GA01, GA09, AD02 chỉ mới sửa trên máy, chưa commit và chưa đóng gói.
- Script `TechExchangeApp/Scripts/don-du-lieu-kiem-thu-ad01-ad02.sql`:
  - Mặc định chỉ thống kê. Đặt `@ThucHien = 1` thì sao lưu vào bảng `*_Backup_AD01_<ngày>`, xóa dữ liệu kiểm thử (05–15/10/2026) và khóa tài khoản thử.
  - Danh sách khóa gồm `nguoimua` (UserId 72). Đây là người mua của dự án mẫu 1035, nên GA18 cần cân nhắc trước khi khóa.
  - Tài khoản `duy_*` không bị khóa.
