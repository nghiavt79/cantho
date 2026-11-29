# Cập nhật mekongx.vn 30/11/2026: rẽ nhánh ký hợp đồng LocalSigner / eContract MobiFone

Gói `deploy-mekongx-2026-11-30.zip` (tại `D:\2026\CanTho`). Chưa chép lên máy chủ.

## Thay đổi

- Bước 7 ký hợp đồng rẽ nhánh theo tham số `ECONTRACT_ENABLED`, chốt cho từng hợp đồng lúc Bên mua bấm "Sẵn sàng ký" (cột `ProjectContracts.SigningProvider`):
  - `0` (đang để trên máy chủ): giữ nguyên ký USB Token qua TechExchange LocalSigner (sgdcnSigner) / OTP.
  - `1`: khóa bản PDF, Bước 7 gửi và phát hành trên eContract MobiFone, hai bên ký trên web eContract; Sàn đồng bộ trạng thái 10 phút/lần, tải PDF đã ký, hoàn thành Bước 7.
- Hợp đồng eContract bị chặn mọi đường ký cũ (OTP, CA từ xa, LocalSigner, ký mô phỏng bảng `EContracts`, tạo xác nhận tạm ứng không còn tự hoàn thành Bước 7).
- Hồ sơ tài khoản thêm ô "Mã số thuế / Số CCCD" (cột mới `Users.SoDinhDanh`), dùng làm `card_id` người ký; trống thì lấy `NhaCungUng.MaSoThue`.
- Hướng dẫn CMS thêm mục "Ký hợp đồng qua eContract MobiFone".
- Commit `ca0307d` (nhánh `claude/sgdcnsigner-mobiphone-signing-857f9c`, chưa push).

## Gói

- Gồm `app/TechExchangeApp.dll`, `sql/them-cot-ma-so-dinh-danh.sql` (= `Scripts/add-users-sodinhdanh.sql`), `HUONG_DAN.txt`. Không đổi `appsettings.json`, `wwwroot`, thư viện.
- **Phải chạy script trước khi chép dll**: dll mới đọc `Users.SoDinhDanh` ở mọi truy vấn tài khoản. Script có thêm 3 nhãn i18n trang Profile; chạy `sqlcmd` có `-f 65001`.
- Máy chủ phải là bản 20/11; nếu chưa chép gói 20/11 thì chạy thêm `sql/dich-tieng-anh-san-pham-ocop.sql` của gói đó (dll gói này đã gồm sửa lỗi 20/11).
- Thư mục publish: `D:\2026\CanThoPublish_20261130`. Từ 20/11 chỉ đổi mã nguồn và view (biên dịch vào `TechExchangeApp.dll`).

## Kiểm tra trên máy local

- Build Release đạt; 129 unit test đạt (7 test mới `EContractSigningServiceTests`: tắt tham số giữ LocalSigner, bật thì khóa PDF, thiếu MST/CCCD không gọi eContract, timeout tạo không cho gửi lại, đã ký thì tải PDF và hoàn thành Bước 7 một lần).
- Chưa chạy thử giao diện trên máy local (DB local chưa có cột `SoDinhDanh`), chưa thử với eContract thật.

## Còn tồn trước khi bật `ECONTRACT_ENABLED = 1`

- Thử thật với MobiFone (Giai đoạn 0, `docs/KichBan_Test_EContract_Mekongx.md`): loại bên tham gia đối tác tổ chức đang để `type = 2` chưa kiểm chứng; gốc tọa độ ô ký.
- PDF tải lên không có dòng "Đại diện Bên A/B" chưa gửi được (chưa có giao diện chọn vùng ký tay).
- Kiểm tra máy chủ đã có bảng `EContractRecipients`, `EContractFields`, `EContractOperations` (script `add-econtract-columns.sql`).
