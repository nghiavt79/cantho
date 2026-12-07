/*
  Tham số hệ thống bổ sung:
  H03 (chốt): đầu mối xử lý khi trợ lý AI trả lời sai và thời hạn lưu hội thoại.
    - AI_CHAT_SUPPORT_CONTACT: đầu mối tiếp nhận, xử lý, đính chính khi trợ lý trả lời sai; hiện trong khung chat.
      Để trống thì không hiện. Mặc định: Trung tâm, điện thoại và email trên website.
    - AI_CHAT_RETENTION_DAYS: đặt 30 ngày nếu đang là 0 (chưa đặt). Giá trị khác đã nhập trên CMS giữ nguyên.
  Số bước giao dịch hiển thị chuyển từ appsettings.json (Workflow:VisibleStepCount) sang tham số:
    - WORKFLOW_VISIBLE_STEPS: 7, 10 hoặc 14 (mặc định 14). Bản mới không đọc appsettings nữa.
  Chạy lại nhiều lần không sao. Nên chạy TRƯỚC khi chép bản mới (thiếu tham số thì bản mới hiện đủ 14 bước).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-tro-ly-ai-va-so-buoc.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_SUPPORT_CONTACT')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('AI_CHAT_SUPPORT_CONTACT',
            N'Trung tâm Ứng dụng Tiến bộ KH&CN TP Cần Thơ, điện thoại 0292 3907 037, email trungtamungdung@cantho.gov.vn',
            N'Đầu mối tiếp nhận, xử lý, đính chính khi trợ lý AI trả lời sai; hiện trong khung chat. Để trống thì không hiện',
            0, 1, 'BAO MAT', 1, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_RETENTION_DAYS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('AI_CHAT_RETENTION_DAYS', N'30',
            N'Số ngày lưu hội thoại trợ lý AI, quá hạn tự xóa. 0 = không tự xóa. Phiếu liên hệ (Góp ý) không bị xóa',
            0, 1, 'BAO MAT', 1, 0);
ELSE
    UPDATE dbo.SYS_PARAMETERS SET Val = N'30'
    WHERE Name = 'AI_CHAT_RETENTION_DAYS' AND LTRIM(RTRIM(ISNULL(Val, N''))) IN (N'', N'0');

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_VISIBLE_STEPS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_VISIBLE_STEPS', N'14',
            N'Số bước giao dịch hiển thị cho người dùng: 7, 10 hoặc 14 (đủ quy trình). Các bước ẩn vẫn được lưu vết',
            0, 1, 'NOTIFICATION', 1, 0);

SELECT Name, Val FROM dbo.SYS_PARAMETERS WHERE Name IN ('AI_CHAT_SUPPORT_CONTACT', 'AI_CHAT_RETENTION_DAYS', 'WORKFLOW_VISIBLE_STEPS');
GO
