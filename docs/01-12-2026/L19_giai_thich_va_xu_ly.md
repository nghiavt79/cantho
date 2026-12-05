# L19 – Sàn nghiêng về thiết bị; mô tả câu mẫu

*Cập nhật: 06/12/2026*

## 1. Nội dung phản hồi

Khi kiểm tra lại, mục L19 vẫn **chưa sửa**:

- Trang Sản phẩm vẫn ghi 105 công nghệ, 4.199 thiết bị và 10 tài sản trí tuệ.
- Cả 10 tài sản trí tuệ đều hiện chung một câu: *"Sản phẩm công nghệ, thiết bị hoặc tài sản trí tuệ sẵn sàng kết nối chuyển giao."*

## 2. Giải thích

**Ý 1 – Sàn nghiêng về thiết bị.** Thiết bị chiếm khoảng 97% số sản phẩm đang đăng, nên người xem có cảm giác đây là nơi bán máy móc hơn là sàn giao dịch công nghệ. Phần mềm không có lỗi. Đây là vấn đề về **nguồn dữ liệu**: cần bổ sung thêm công nghệ và tài sản trí tuệ.

**Ý 2 – Mô tả câu mẫu.** 10 tài sản trí tuệ đã có phần mô tả chi tiết nhưng còn trống phần **mô tả ngắn**. Ở trang danh sách, mỗi thẻ sản phẩm chỉ hiện phần mô tả ngắn. Mục nào chưa có mô tả ngắn thì hệ thống tự hiện câu mặc định, nên cả 10 mục trùng một câu.

## 3. Cách xử lý

| Ý | Việc làm | Bên thực hiện | Tình trạng |
|---|---|---|---|
| Ý 2 | Soạn mô tả ngắn riêng cho 10 tài sản trí tuệ (tiếng Việt và tiếng Anh), tóm từ mô tả chi tiết sẵn có, không thêm thông tin mới | Đơn vị kỹ thuật | Đã soạn và chạy thử đạt; chờ cập nhật lên sàn |
| Ý 1 | Bổ sung công nghệ, tài sản trí tuệ (từ các trường, viện, doanh nghiệp) để cân đối cơ cấu sản phẩm | Trung tâm cung cấp nguồn, đơn vị kỹ thuật nhập lên sàn | Chờ Trung tâm |

## 4. Mô tả ngắn đã soạn

| # | Tài sản trí tuệ | Mô tả ngắn |
|---|---|---|
| 1 | Bộ điều khiển IoT dùng cho thiết bị lọc nước | Đơn giải pháp hữu ích số 2-2019-00005: bộ điều khiển IoT giám sát, vận hành thiết bị lọc nước từ xa. |
| 2 | Máy cán vỏ dừa | Đơn sáng chế số 1-2017-04153: máy cán, xử lý vỏ dừa phục vụ sơ chế nguyên liệu từ dừa. |
| 3 | Máy tách cuống ớt | Đơn sáng chế số 1-2019-04725: máy tách cuống ớt tự động, giảm công lao động khi sơ chế ớt. |
| 4 | Phương pháp mô phỏng liên kết phân tử Xystein trên bề mặt kim loại bạc | Bằng độc quyền sáng chế số 54675: mô phỏng liên kết Cystein trên bề mặt bạc, ứng dụng vật liệu nano. |
| 5 | Phương pháp sản xuất giống tôm càng xanh | Đơn sáng chế số 1-2010-01458: phương pháp sản xuất, ương giống tôm càng xanh cho nuôi thủy sản. |
| 6 | Quy trình chế biến nước ép gấc - cà rốt | Đơn sáng chế số 1-2017-01652: quy trình chế biến nước ép gấc – cà rốt giàu beta-carotene. |
| 7 | Quy trình nuôi tôm thẻ chân trắng siêu thâm canh trong hệ thống tuần hoàn kết hợp đa loài | Bằng độc quyền giải pháp hữu ích số 4743: nuôi tôm thẻ siêu thâm canh, tuần hoàn nước, kết hợp đa loài. |
| 8 | Quy trình xử lý nước cấp sinh hoạt bằng plasma lạnh | Đơn sáng chế số 1-2018-04189: quy trình dùng plasma lạnh xử lý, khử trùng nước cấp sinh hoạt. |
| 9 | Thiết bị đo kích thước ô tô tự động, không tiếp xúc | Đơn sáng chế số 1-2019-03118: thiết bị đo kích thước ô tô tự động, không tiếp xúc, dùng trong kiểm định. |
| 10 | Thiết bị tước chỉ xơ dừa | Đơn sáng chế số 1-2017-04842: thiết bị tách chỉ xơ từ vỏ dừa cho ngành chế biến sản phẩm dừa. |

Bản tiếng Anh tương ứng có trong script cập nhật.

## 5. Cập nhật lên sàn

- Script: `TechExchangeApp/Scripts/l19-mo-ta-ngan-tai-san-tri-tue.sql` (cách chạy ghi ở đầu file, bắt buộc có cờ `-f 65001`).
- Script tìm sản phẩm theo tên, chỉ điền vào mục còn trống mô tả ngắn, nên chạy lại nhiều lần không ghi đè.
- Sau khi chạy: mở trang Sản phẩm, chọn bộ lọc "Tài sản trí tuệ" để kiểm tra 10 thẻ đã có mô tả riêng.
