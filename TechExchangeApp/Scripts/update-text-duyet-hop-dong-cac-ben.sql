-- Hồ sơ không có tư vấn viên chỉ cần 2 bên duyệt: bỏ chữ "3 bên" ở câu nhắc bước ký hợp đồng.
-- Chạy lại nhiều lần không sao. Chạy bằng sqlcmd phải kèm -f 65001. Khởi động lại web để nhận câu mới.
UPDATE dbo.UiTranslations
SET Vi = REPLACE(Vi, N'tất cả 3 bên đã duyệt', N'tất cả các bên đã duyệt'),
    En = REPLACE(En, N'all 3 parties approved', N'all parties approved')
WHERE [Key] = N'contract.message.mustCompleteStep6';
