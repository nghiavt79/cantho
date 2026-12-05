# L11 – Tin tìm mua cũ vẫn hiển thị

*Cập nhật: 06/12/2026*

## 1. Nội dung phản hồi

Trang Tìm mua công nghệ còn nhiều tin đăng từ 2023–2025. Đề nghị cho tin tự hết hạn, đóng tin, đánh dấu "đã kết nối".

## 2. Giải thích

- Các tin tìm mua hiện có được lấy từ Sàn Giao dịch Công nghệ TP.HCM, nên ngày đăng là ngày gốc từ nguồn.
- Nếu ẩn toàn bộ tin cũ thì chuyên mục sẽ gần như trống. Vì vậy **giữ các tin đang công khai** và chỉ ẩn ngày đăng.
- CMS đã có sẵn hai thông tin **Trạng thái nhu cầu** (Đang tiếp nhận / Đang xử lý / Đã kết thúc) và **Hạn tiếp nhận**, nhưng trước đây trang công khai chưa dùng đến.

## 3. Cách xử lý

| Việc làm | Tình trạng |
|---|---|
| Tin có Trạng thái "Đã kết thúc" hoặc đã quá Hạn tiếp nhận tự ẩn khỏi danh sách, trang chủ và mục tin liên quan; trang chi tiết vẫn mở được | Đã xong; chờ cập nhật lên sàn |
| Thẻ tin hiện Hạn tiếp nhận (nếu có nhập) | Đã xong; chờ cập nhật lên sàn |
| Tạm ẩn ngày đăng ở trang danh sách, trang chi tiết và mục tin liên quan | Đã xong; chờ cập nhật lên sàn |
| Ô "Từ khóa phổ biến" chỉ hiện từ khóa có tin | Đã xong; chờ cập nhật lên sàn |

Các tin hiện tại không bị ẩn, vì chưa tin nào được đặt "Đã kết thúc" hoặc có Hạn tiếp nhận.

## 4. Hướng dẫn quản trị viên

Vào **CMS → Tìm mua công khai**, mở tin cần đóng:

- Chọn **Trạng thái nhu cầu = Đã kết thúc** khi tin đã kết nối xong hoặc không còn nhu cầu; hoặc
- Nhập **Hạn tiếp nhận**; quá ngày này tin tự ẩn khỏi danh sách.

Hướng dẫn đã được bổ sung vào trang Hướng dẫn sử dụng CMS.
