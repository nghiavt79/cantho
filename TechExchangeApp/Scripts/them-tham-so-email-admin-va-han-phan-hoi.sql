/*
  Thông báo admin và hạn phản hồi (SLA) các bước giao dịch.
    - WORKFLOW_ADMIN_EMAILS: email admin nhận bản sao thông báo các bước giao dịch, cách nhau bằng dấu ;
      Để trống thì không gửi (mặc định).
    - WORKFLOW_SLA_ENABLED: bật/tắt hạn phản hồi (true/false). Mặc định false (tắt).
    - WORKFLOW_SLA_HOURS: hạn phản hồi từng bước, dạng "bước:giờ" cách nhau bằng dấu ;  ví dụ 2:48;3:120;6:72
      Bước không ghi thì không có hạn. Để trống thì không hiện hạn, không nhắc (mặc định).
    - Chữ hiển thị hạn phản hồi trên trang hồ sơ (tiếng Việt, tiếng Anh).
  Chạy lại nhiều lần không sao (không ghi đè giá trị đã nhập trên CMS).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-tham-so-email-admin-va-han-phan-hoi.sql -o ket-qua.txt
  Sau khi chạy phải khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_ADMIN_EMAILS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_ADMIN_EMAILS', N'',
            N'Email admin nhận bản sao thông báo các bước giao dịch và nhắc quá hạn, cách nhau bằng dấu ;. Để trống thì không gửi',
            0, 1, 'NOTIFICATION', 1, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_ENABLED')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_ENABLED', N'false',
            N'Bật hạn phản hồi các bước giao dịch (true/false): hiện hạn trên hồ sơ, nhắc email khi quá hạn. Hạn từng bước ở WORKFLOW_SLA_HOURS',
            0, 1, 'NOTIFICATION', 1, 0);

IF NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_HOURS')
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_HOURS', N'',
            N'Hạn phản hồi từng bước, dạng bước:giờ cách nhau bằng dấu ; (ví dụ 2:48;3:120;6:72). Bước không ghi thì không có hạn. Chỉ dùng khi WORKFLOW_SLA_ENABLED = true',
            0, 1, 'NOTIFICATION', 1, 0);

MERGE dbo.UiTranslations AS t
USING (VALUES
    (N'proj.nav.slaDue',     N'Hạn phản hồi bước {0}: {1}',                 N'Step {0} response due: {1}'),
    (N'proj.nav.slaOverdue', N'Quá hạn',                                     N'Overdue'),
    (N'proj.nav.slaHint',    N'Hạn {0} giờ, tính từ lần chuyển bước {1}',    N'{0}-hour limit, counted from the last step change at {1}')
) AS s ([Key], Vi, En)
ON t.[Key] = s.[Key]
WHEN NOT MATCHED THEN INSERT ([Key], Vi, En, Creator) VALUES (s.[Key], s.Vi, s.En, 'sla-seed');

SELECT Name, Val FROM dbo.SYS_PARAMETERS WHERE Name IN ('WORKFLOW_ADMIN_EMAILS', 'WORKFLOW_SLA_ENABLED', 'WORKFLOW_SLA_HOURS');
SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] LIKE N'proj.nav.sla%';
GO
