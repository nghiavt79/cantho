/*
    Bật hạn phản hồi (SLA) các bước giao dịch và email Trung tâm nhận bản sao thông báo.
    Chạy: sqlcmd ... -f 65001 -I -b -s "|" -W -i bat-han-phan-hoi-giao-dich.sql -o ket-qua.txt
    Chạy lại nhiều lần không sao. Muốn tắt: sửa WORKFLOW_SLA_ENABLED = false trên CMS.

    - WORKFLOW_ADMIN_EMAILS = luongvhung@gmail.com
    - WORKFLOW_SLA_ENABLED  = true
    - WORKFLOW_SLA_HOURS    = hạn từng bước (giờ, tính cả ngày nghỉ):
         1 Yêu cầu chuyển giao công nghệ   48   (2 ngày)
         2 Thỏa thuận bảo mật (NDA)        72   (3 ngày)
         3 Yêu cầu báo giá (RFQ)           72   (3 ngày)
         4 Nộp hồ sơ đề xuất              168   (7 ngày)
         5 Đàm phán thương mại            168   (7 ngày)
         6 Kiểm tra pháp lý                72   (3 ngày)
         7 Ký hợp đồng                    120   (5 ngày)
         8 Xác nhận tạm ứng               120   (5 ngày)
         9 Thử nghiệm Pilot               720   (30 ngày)
        10 Bàn giao & triển khai thiết bị 720   (30 ngày)
        11 Đào tạo & chuyển giao vận hành 336   (14 ngày)
        12 Bàn giao hồ sơ kỹ thuật        168   (7 ngày)
        13 Nghiệm thu                     168   (7 ngày)
        14 Thanh lý hợp đồng              168   (7 ngày)
    Hạn tính từ lần chuyển bước gần nhất. Hồ sơ quá hạn được nhắc email mỗi ngày một lần (từ 8 giờ)
    cho bên mua, bên bán và WORKFLOW_ADMIN_EMAILS.
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

DECLARE @emails NVARCHAR(500) = N'luongvhung@gmail.com';
DECLARE @hours  NVARCHAR(500) = N'1:48;2:72;3:72;4:168;5:168;6:72;7:120;8:120;9:720;10:720;11:336;12:168;13:168;14:168';

IF EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_ADMIN_EMAILS')
    UPDATE dbo.SYS_PARAMETERS SET Val = @emails, Activated = 1 WHERE Name = 'WORKFLOW_ADMIN_EMAILS';
ELSE
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_ADMIN_EMAILS', @emails,
            N'Email admin nhận bản sao thông báo các bước giao dịch và nhắc quá hạn, cách nhau bằng dấu ;. Để trống thì không gửi',
            0, 1, 'NOTIFICATION', 1, 0);

IF EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_HOURS')
    UPDATE dbo.SYS_PARAMETERS SET Val = @hours, Activated = 1 WHERE Name = 'WORKFLOW_SLA_HOURS';
ELSE
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_HOURS', @hours,
            N'Hạn phản hồi từng bước, dạng bước:giờ cách nhau bằng dấu ; (ví dụ 2:48;3:120;6:72). Bước không ghi thì không có hạn. Chỉ dùng khi WORKFLOW_SLA_ENABLED = true',
            0, 1, 'NOTIFICATION', 1, 0);

IF EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = 'WORKFLOW_SLA_ENABLED')
    UPDATE dbo.SYS_PARAMETERS SET Val = N'true', Activated = 1 WHERE Name = 'WORKFLOW_SLA_ENABLED';
ELSE
    INSERT INTO dbo.SYS_PARAMETERS(Name, Val, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
    VALUES ('WORKFLOW_SLA_ENABLED', N'true',
            N'Bật hạn phản hồi các bước giao dịch (true/false): hiện hạn trên hồ sơ, nhắc email khi quá hạn. Hạn từng bước ở WORKFLOW_SLA_HOURS',
            0, 1, 'NOTIFICATION', 1, 0);

-- Kết quả: 3 tham số
SELECT Name, Val FROM dbo.SYS_PARAMETERS
WHERE Name IN ('WORKFLOW_ADMIN_EMAILS', 'WORKFLOW_SLA_ENABLED', 'WORKFLOW_SLA_HOURS')
ORDER BY Name;

-- Số hồ sơ giao dịch chưa hoàn thành (sẽ được tính hạn; hồ sơ cũ đứng lâu sẽ bị nhắc quá hạn)
SELECT COUNT(*) AS SoHoSoChuaHoanThanh FROM dbo.Projects WHERE ISNULL(StatusId, 0) <> 3;
