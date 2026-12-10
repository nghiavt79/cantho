/*
  Cập nhật CSDL mekongx.vn 11/12/2026 - chạy TRƯỚC khi chép bản mới, chạy lại nhiều lần không sao:
    1. Thêm tham số SIGNING_REQUIRE_TRUSTED_CA (mặc định false)
    2. Hồ sơ chưa chọn nhà cung ứng mà bước báo giá đã bị đánh dấu xong: trả về đang thực hiện
    3. NDA ghi nhầm Bên B là Trung tâm: sửa thành nhà cung ứng của sản phẩm
  sqlcmd -S <server> -d <CSDL> -E -f 65001 -I -b -i sql\cap-nhat-2026-12-11.sql
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;
SET XACT_ABORT ON;
BEGIN TRAN;

INSERT INTO dbo.SYS_PARAMETERS (Name, Val, Type, Description, IsSystem, Activated, Domain, LanguageId, ParentId)
SELECT N'SIGNING_REQUIRE_TRUSTED_CA', N'false', 3,
    N'Ký USB Token: true = chỉ nhận chứng thư do tổ chức chứng thực được máy chủ tin cậy cấp, chưa bị thu hồi. Mặc định false', 0, 1, N'SIGNING', 1, 0
WHERE NOT EXISTS (SELECT 1 FROM dbo.SYS_PARAMETERS WHERE Name = N'SIGNING_REQUIRE_TRUSTED_CA');

DECLARE @p TABLE (Id int);
INSERT INTO @p
SELECT p.Id FROM dbo.Projects p
JOIN dbo.ProjectSteps s ON s.ProjectId = p.Id AND s.StepNumber = 4 AND s.StatusId = 2
WHERE p.SelectedSellerId IS NULL
  AND NOT EXISTS (SELECT 1 FROM dbo.ProjectSteps x WHERE x.ProjectId = p.Id AND x.StepNumber > 4 AND x.StatusId = 2)
  AND NOT EXISTS (SELECT 1 FROM dbo.NegotiationForms n WHERE n.ProjectId = p.Id)
  AND NOT EXISTS (SELECT 1 FROM dbo.ProjectContracts c WHERE c.ProjectId = p.Id);

UPDATE s SET StatusId = CASE StepNumber WHEN 4 THEN 1 ELSE 0 END, CompletedDate = NULL
FROM dbo.ProjectSteps s JOIN @p p ON p.Id = s.ProjectId
WHERE s.StepNumber IN (4, 5);

SELECT N'Hồ sơ trả về bước báo giá' AS Muc, Id FROM @p;

DECLARE @nda TABLE (Id int, Cu nvarchar(200), Moi nvarchar(200));
UPDATE n SET BenB = LEFT(x.Ten, 200)
OUTPUT inserted.Id, deleted.BenB, inserted.BenB INTO @nda
FROM dbo.NDAAgreements n
CROSS APPLY (
    SELECT TOP 1 COALESCE(
        CASE WHEN sp.OwnerType = 2 THEN NULLIF(LTRIM(RTRIM(sp.HoTen)), N'') END,
        NULLIF(LTRIM(RTRIM(ncu.FullName)), N''),
        NULLIF(LTRIM(RTRIM(sp.HoTen)), N'')) AS Ten
    FROM dbo.TechTransferRequests t
    JOIN dbo.SanPhamCNTB sp ON sp.ID = t.FromId AND ISNULL(t.TypeData, 1) = 1
    LEFT JOIN dbo.NhaCungUng ncu ON ncu.CungUngId = sp.NCUId
    WHERE t.ProjectId = n.ProjectId ORDER BY t.Id) x
WHERE n.BenB LIKE N'Trung tâm Thông tin%' AND x.Ten IS NOT NULL AND x.Ten <> n.BenB;

SELECT N'NDA đã sửa Bên B' AS Muc, * FROM @nda;

COMMIT;
GO
