# H03 – Trợ lý AI: dữ liệu và trách nhiệm

*Cập nhật: 07/12/2026*

## 1. Nội dung phản hồi

Trung tâm hỏi về Trợ lý AI trên sàn:

- Trợ lý lấy dữ liệu từ đâu?
- Trả lời sai thì ai chịu trách nhiệm?
- Có chuyển sang người thật không?
- Hội thoại lưu ở đâu, trong bao lâu?

Nhận xét kèm theo:

- Khung chat chưa báo cho người dùng biết dữ liệu được xử lý thế nào.
- Hội thoại chưa tự xóa theo thời hạn.
- Cần hạn chế dữ liệu gửi cho nhà cung cấp AI.

## 2. Trả lời

| Câu hỏi | Trả lời |
|---|---|
| Lấy dữ liệu từ đâu | Trợ lý chỉ tra cứu nội dung đã đăng trên sàn: công nghệ, thiết bị, nhà cung ứng, chuyên gia, tin bài. Trợ lý không lấy thông tin từ Internet. Khi sàn không có dữ liệu phù hợp, trợ lý đề nghị người dùng để lại thông tin liên hệ để cán bộ tư vấn. |
| Gửi dữ liệu cho nhà cung cấp AI | Chế độ dùng OpenAI để viết câu trả lời đang **tắt**. Khi chế độ này tắt, không có dữ liệu nào gửi ra ngoài. Nếu sau này bật, chỉ gửi câu hỏi và nội dung công khai liên quan. Số điện thoại, email trong câu hỏi được che trước khi gửi. Họ tên và thông tin liên hệ người dùng để lại không gửi ra ngoài. |
| Chuyển người thật | Người dùng để lại họ tên, số điện thoại, email ngay trong khung chat. Phiếu được lưu ở mục **Góp ý & liên hệ** trên trang quản trị để cán bộ tiếp nhận và gọi lại. |
| Hội thoại lưu ở đâu | Hội thoại lưu trong cơ sở dữ liệu của sàn, không lưu ở hệ thống bên ngoài. Mỗi phiên giữ tối đa 30 tin nhắn gần nhất. |
| Lưu bao lâu | Đã bổ sung chức năng **tự xóa hội thoại quá hạn**. Thời hạn do Trung tâm quy định, cán bộ quản trị nhập vào tham số hệ thống. Phiếu liên hệ ở mục Góp ý không bị xóa theo thời hạn này. |
| Trả lời sai ai chịu | Câu trả lời của trợ lý chỉ để tham khảo; thông tin chính thức do Trung tâm và nhà cung ứng xác nhận. Đề nghị Trung tâm cử đầu mối tiếp nhận, xử lý và đính chính khi trợ lý trả lời sai (mục 4). |

## 3. Các điểm đã bổ sung

Ba điểm sau đã hoàn thành, sẽ cập nhật lên sàn trong đợt này:

1. **Thông báo trong khung chat.** Ngay dưới lời chào có dòng: *"Trợ lý tự động trả lời dựa trên dữ liệu đã đăng trên Sàn, chỉ để tham khảo; nội dung chính thức do Trung tâm và nhà cung ứng xác nhận. Hội thoại được lưu … ngày trên hệ thống của Sàn, sau đó tự xóa."* Ô để lại liên hệ có thêm dòng: *"Thông tin liên hệ chỉ dùng để cán bộ của Sàn liên hệ hỗ trợ anh/chị, không chuyển cho bên khác."*
2. **Tự xóa hội thoại theo thời hạn.** Tham số **AI_CHAT_RETENTION_DAYS** (số ngày lưu). Hệ thống kiểm tra 6 giờ một lần và xóa các phiên hội thoại không có tin mới quá số ngày quy định. Để 0 thì không xóa. Hướng dẫn đã có trong mục Hướng dẫn CMS.
3. **Che thông tin cá nhân.** Nếu Trung tâm bật chế độ OpenAI, số điện thoại và email trong câu hỏi được thay bằng [số điện thoại], [email] trước khi gửi đi.

## 4. Đề nghị Trung tâm chốt bằng văn bản

1. **Thời hạn lưu hội thoại**, ví dụ 90 ngày. Đơn vị kỹ thuật cấu hình trong 05 ngày làm việc kể từ khi Trung tâm chốt.
2. **Đầu mối** tiếp nhận phiếu liên hệ từ khung chat và xử lý, đính chính khi trợ lý trả lời sai.
3. **Có bật chế độ OpenAI hay không.** Nếu giữ tắt, trợ lý trả lời theo kết quả tra cứu trên sàn và không gửi dữ liệu ra ngoài.

## 5. Ghi chú cho đội kỹ thuật (không gửi khách)

- Commit H03 chưa có; chạy `TechExchangeApp/Scripts/them-tham-so-luu-hoi-thoai-ai.sql` (sqlcmd `-f 65001`) khi lên máy chủ; script chỉ thêm tham số, giá trị mặc định 0.
- Cần kiểm tra trên máy chủ: `AiChat:UseOpenAiResponses` và `OpenAI:ApiKey` trong appsettings của mekongx có đang bật không, để khẳng định câu "đang tắt" ở mục 2.
