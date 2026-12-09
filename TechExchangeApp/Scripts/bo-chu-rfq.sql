/*
Bỏ chữ "RFQ" trên giao diện theo yêu cầu Trung tâm (09/12/2026): "Yêu cầu báo giá (RFQ)" -> "Yêu cầu báo giá".
- Chuỗi giao diện: dash.step.3, seller.pd.rfq, workflow.step.3 (cả bản tiếng Anh).
- Tên bước 3 đã lưu trong ProjectSteps của các dự án đã tạo.
Chạy lại nhiều lần không sao. Chạy xong khởi động lại ứng dụng (bản dịch giao diện được giữ trong bộ nhớ).
sqlcmd -S <server> -d <db> -E -f 65001 -i bo-chu-rfq.sql
*/
SET QUOTED_IDENTIFIER ON;
SET NOCOUNT ON;

UPDATE dbo.UiTranslations
SET Vi = N'Yêu cầu báo giá', En = N'Request for quotation'
WHERE [Key] IN (N'dash.step.3', N'seller.pd.rfq', N'workflow.step.3');
PRINT N'Chuỗi giao diện đã đổi: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

UPDATE dbo.ProjectSteps
SET StepName = N'Yêu cầu báo giá'
WHERE StepName = N'Yêu cầu báo giá (RFQ)';
PRINT N'Tên bước dự án đã đổi: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

SELECT [Key], Vi, En FROM dbo.UiTranslations WHERE [Key] IN (N'dash.step.3', N'seller.pd.rfq', N'workflow.step.3');
GO
