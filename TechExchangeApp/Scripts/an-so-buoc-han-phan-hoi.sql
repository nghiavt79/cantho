/*
    H01 – Bỏ số bước trong ô hạn phản hồi trên trang hồ sơ giao dịch
    ("Hạn phản hồi bước 6: …" -> "Hạn phản hồi: …").
    Chạy: sqlcmd ... -f 65001 -I -b -i an-so-buoc-han-phan-hoi.sql
    Chạy lại nhiều lần không sao.
*/
SET NOCOUNT ON;
UPDATE dbo.UiTranslations SET Vi = N'Hạn phản hồi: {1}', En = N'Response due: {1}'
WHERE [Key] = N'proj.nav.slaDue';
UPDATE dbo.UiTranslations SET Vi = N'Hạn {0} giờ, tính từ lần chuyển bước gần nhất lúc {1}', En = N'{0}-hour limit, counted from the last step change at {1}'
WHERE [Key] = N'proj.nav.slaHint';
SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] LIKE N'proj.nav.sla%';
GO
