/*
Thêm cột Users.SoDinhDanh (MST doanh nghiệp / CCCD cá nhân) cho Hồ sơ tài khoản.
Dùng làm card_id người ký khi gửi hợp đồng sang eContract MobiFone (Bước 7).
Chạy TRƯỚC khi deploy code mới (code đọc cột này ở mọi truy vấn Users).
An toàn, chạy lại được (idempotent). Chạy bằng: sqlcmd ... -f 65001 -i add-users-sodinhdanh.sql
*/
SET NOCOUNT ON;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID('dbo.Users') AND name = 'SoDinhDanh'
)
BEGIN
    ALTER TABLE dbo.Users ADD SoDinhDanh NVARCHAR(20) NULL;
    PRINT 'Users.SoDinhDanh added';
END
ELSE
    PRINT 'Users.SoDinhDanh already exists';

-- Nhãn giao diện trang Hồ sơ (vi/en)
DECLARE @s TABLE(k NVARCHAR(250), vi NVARCHAR(700), en NVARCHAR(700));
INSERT INTO @s VALUES
 (N'profile.soDinhDanh',     N'Mã số thuế / Số CCCD',                                         N'Tax code / Citizen ID number'),
 (N'profile.soDinhDanhPh',   N'Doanh nghiệp nhập MST, cá nhân nhập số CCCD',                  N'Businesses enter tax code, individuals enter citizen ID'),
 (N'profile.soDinhDanhHint', N'Dùng khi ký hợp đồng điện tử bằng chữ ký số; phải khớp với chứng thư số trên USB Token.', N'Used when signing e-contracts with a digital signature; must match the certificate on your USB Token.');
INSERT INTO dbo.UiTranslations([Key],Vi,En,Creator)
SELECT s.k,s.vi,s.en,'econtract-sodinhdanh' FROM @s s WHERE NOT EXISTS(SELECT 1 FROM dbo.UiTranslations t WHERE t.[Key]=s.k);
SELECT @@ROWCOUNT AS InsertedTranslations;
