/*
  H03: thời hạn lưu hội thoại trợ lý AI.
    - AI_CHAT_RETENTION_DAYS: số ngày lưu hội thoại; quá hạn hệ thống tự xóa cả phiên và tin nhắn (6 giờ quét một lần).
      0 = không tự xóa (mặc định). Trung tâm chốt số ngày rồi sửa giá trị trên CMS (Tham số hệ thống).
    - Phiếu liên hệ người dùng để lại trong khung chat (mục Góp ý) không bị xóa theo tham số này.
  Chạy lại nhiều lần không sao (không ghi đè giá trị đã nhập trên CMS).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-luu-hoi-thoai-ai.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_RETENTION_DAYS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('AI_CHAT_RETENTION_DAYS', N'0',
            N'Số ngày lưu hội thoại trợ lý AI, quá hạn tự xóa. 0 = không tự xóa. Phiếu liên hệ (Góp ý) không bị xóa',
            0, 1, 'BAO MAT', 1, 0);

SELECT Name, Val, Domain FROM dbo.SYS_PARAMETERS WHERE Name = 'AI_CHAT_RETENTION_DAYS';
SELECT COUNT(*) AS SoPhienAI, MIN(ISNULL(LastMessageAt, CreatedAt)) AS CuNhat FROM dbo.AiChatSessions;
GO
