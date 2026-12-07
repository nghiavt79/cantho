/*
  H02: đơn đặt mua / quan tâm (OCOP, thiết bị mua trực tiếp) – lịch sử thao tác và khiếu nại / đổi trả.
    1. Bảng OcopOrderHistories: mỗi lần tạo, xác nhận, hoàn tất, hủy (kèm lý do), cập nhật giá trị - thanh toán,
       khiếu nại, phản hồi đều ghi một dòng (ai, vai trò, lúc nào, trạng thái trước/sau).
    2. Bảng OcopOrderComplaints: khiếu nại / yêu cầu đổi trả của người mua; nhà cung ứng hoặc quản trị Sàn phản hồi, đóng.
    3. Ghi bù lịch sử cho đơn đã có (dòng "Người mua gửi yêu cầu" theo ngày tạo, dòng trạng thái hiện tại theo ngày sửa).
  Chạy lại nhiều lần không sao. Phải chạy TRƯỚC khi chép bản ứng dụng mới (bản mới đọc 2 bảng này).
  CÁCH CHẠY (bắt buộc -f 65001):
    sqlcmd -S <server> -d <db> -U <user> -P <pwd> -f 65001 -I -b -s "|" -W -i them-lich-su-va-khieu-nai-don-dat-mua.sql -o ket-qua.txt
*/
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET NOCOUNT ON;
GO

IF OBJECT_ID('dbo.OcopOrderHistories', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OcopOrderHistories (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OcopOrderHistories PRIMARY KEY,
        OrderId       INT NOT NULL,
        HanhDong      NVARCHAR(100) NOT NULL,
        TuTrangThai   INT NULL,
        DenTrangThai  INT NULL,
        NoiDung       NVARCHAR(2000) NULL,
        NguoiThucHien INT NULL,
        VaiTro        NVARCHAR(50) NULL,
        NgayTao       DATETIME2 NOT NULL CONSTRAINT DF_OcopOrderHistories_NgayTao DEFAULT (GETDATE())
    );
    CREATE INDEX IX_OcopOrderHistories_OrderId ON dbo.OcopOrderHistories (OrderId, NgayTao);
    PRINT N'Đã tạo bảng OcopOrderHistories.';
END
GO

IF OBJECT_ID('dbo.OcopOrderComplaints', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.OcopOrderComplaints (
        Id            INT IDENTITY(1,1) NOT NULL CONSTRAINT PK_OcopOrderComplaints PRIMARY KEY,
        OrderId       INT NOT NULL,
        Loai          INT NOT NULL CONSTRAINT DF_OcopOrderComplaints_Loai DEFAULT (1),      -- 1 Khiếu nại, 2 Đổi trả
        NoiDung       NVARCHAR(2000) NOT NULL,
        TrangThai     INT NOT NULL CONSTRAINT DF_OcopOrderComplaints_TrangThai DEFAULT (1), -- 1 Chờ xử lý, 2 Đã phản hồi, 3 Đã đóng
        PhanHoi       NVARCHAR(2000) NULL,
        NguoiPhanHoi  INT NULL,
        VaiTroPhanHoi NVARCHAR(50) NULL,
        NgayPhanHoi   DATETIME2 NULL,
        NguoiTao      INT NOT NULL,
        NgayTao       DATETIME2 NOT NULL CONSTRAINT DF_OcopOrderComplaints_NgayTao DEFAULT (GETDATE()),
        NgayDong      DATETIME2 NULL
    );
    CREATE INDEX IX_OcopOrderComplaints_OrderId ON dbo.OcopOrderComplaints (OrderId, TrangThai);
    PRINT N'Đã tạo bảng OcopOrderComplaints.';
END
GO

/* Ghi bù lịch sử cho đơn chưa có dòng lịch sử nào */
INSERT INTO dbo.OcopOrderHistories (OrderId, HanhDong, TuTrangThai, DenTrangThai, NoiDung, NguoiThucHien, VaiTro, NgayTao)
SELECT o.Id, N'Người mua gửi yêu cầu', NULL, 1, N'Số lượng ' + CAST(o.SoLuong AS NVARCHAR(10)) + N' (ghi bù từ dữ liệu cũ)', o.NguoiTao, N'Người mua', o.NgayTao
FROM dbo.OcopOrderRequests o
WHERE NOT EXISTS (SELECT 1 FROM dbo.OcopOrderHistories h WHERE h.OrderId = o.Id);
PRINT N'Số đơn ghi bù dòng tạo: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));

INSERT INTO dbo.OcopOrderHistories (OrderId, HanhDong, TuTrangThai, DenTrangThai, NoiDung, NguoiThucHien, VaiTro, NgayTao)
SELECT o.Id,
       CASE o.StatusId WHEN 2 THEN N'Xác nhận đơn' WHEN 3 THEN N'Hoàn tất đơn' ELSE N'Hủy đơn' END,
       NULL, o.StatusId, N'Ghi bù từ dữ liệu cũ (không rõ chi tiết từng bước)', o.NguoiSua,
       CASE WHEN o.NguoiSua = o.NguoiTao THEN N'Người mua' ELSE N'Nhà cung ứng' END,
       ISNULL(o.NgaySua, o.NgayTao)
FROM dbo.OcopOrderRequests o
WHERE o.StatusId IN (2, 3, 4)
  AND NOT EXISTS (SELECT 1 FROM dbo.OcopOrderHistories h WHERE h.OrderId = o.Id AND h.DenTrangThai = o.StatusId);
PRINT N'Số đơn ghi bù dòng trạng thái hiện tại: ' + CAST(@@ROWCOUNT AS NVARCHAR(10));
GO

SELECT (SELECT COUNT(*) FROM dbo.OcopOrderRequests) AS SoDon,
       (SELECT COUNT(*) FROM dbo.OcopOrderHistories) AS SoDongLichSu,
       (SELECT COUNT(*) FROM dbo.OcopOrderComplaints) AS SoKhieuNai;
GO
