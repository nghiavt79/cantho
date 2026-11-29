# Cập nhật mekongx.vn 30/11/2026: rẽ nhánh ký hợp đồng LocalSigner / eContract MobiFone

Gói `deploy-mekongx-2026-11-30.zip` (tại `D:\2026\CanTho`). **Đã lên máy chủ** (kiểm tra 30/11, xem mục "Kiểm tra trên mekongx.vn").

## Thay đổi

- Bước 7 ký hợp đồng rẽ nhánh theo tham số `ECONTRACT_ENABLED`, chốt cho từng hợp đồng lúc Bên mua bấm "Sẵn sàng ký" (cột `ProjectContracts.SigningProvider`):
  - `0` (đang để trên máy chủ): giữ nguyên ký USB Token qua TechExchange LocalSigner (sgdcnSigner) / OTP.
  - `1`: khóa bản PDF, Bước 7 gửi và phát hành trên eContract MobiFone, hai bên ký trên web eContract; Sàn đồng bộ trạng thái 10 phút/lần, tải PDF đã ký, hoàn thành Bước 7.
- Hợp đồng eContract bị chặn mọi đường ký cũ (OTP, CA từ xa, LocalSigner, ký mô phỏng bảng `EContracts`, tạo xác nhận tạm ứng không còn tự hoàn thành Bước 7).
- Hồ sơ tài khoản thêm ô "Mã số thuế / Số CCCD" (cột mới `Users.SoDinhDanh`), dùng làm `card_id` người ký; trống thì lấy `NhaCungUng.MaSoThue`.
- Hướng dẫn CMS thêm mục "Ký hợp đồng qua eContract MobiFone".
- Mẫu hợp đồng `wwwroot/templates/contract_chuyen_giao_cong_nghe.html`: khối chữ ký không còn bị ngắt sang 2 trang (chạy thử local thấy "ĐẠI DIỆN BÊN A/B" ở trang 4, dòng "(Ký, ghi rõ họ tên…)" và tên ở trang 5). Chỉ áp dụng hợp đồng soạn mới; hợp đồng đã soạn giữ nội dung cũ, vùng ký eContract vẫn đặt đúng dưới dòng "(Ký…)".
- 2 mẫu hợp đồng theo cách ký, soạn tự động chọn theo `ECONTRACT_ENABLED`: `contract_chuyen_giao_cong_nghe.html` (LocalSigner, lập 04 bản) và `contract_chuyen_giao_cong_nghe_econtract.html` (mới: Điều 17 ghi hợp đồng điện tử ký số trên eContract, dòng dưới "Đại diện Bên A/B" ghi ký số trên eContract). Thiếu file mẫu eContract thì dùng mẫu chung.
- Commit `ca0307d`, `cc4b5ec`, `97fd49e` (nhánh `claude/sgdcnsigner-mobiphone-signing-857f9c`, đã push 30/11, chưa gộp `master`).

## Gói

- Gồm `app/TechExchangeApp.dll`, `app/wwwroot/templates/contract_chuyen_giao_cong_nghe.html`, `app/wwwroot/templates/contract_chuyen_giao_cong_nghe_econtract.html` (file mới), `sql/them-cot-ma-so-dinh-danh.sql` (= `Scripts/add-users-sodinhdanh.sql`), `HUONG_DAN.txt`. Không đổi `appsettings.json`, thư viện; `wwwroot` đổi 1 file mẫu và thêm 1 file mẫu.
- Gói đóng lại sau khi sửa khối chữ ký và tách 2 mẫu (ghi đè bản zip cùng ngày).
- **Phải chạy script trước khi chép dll**: dll mới đọc `Users.SoDinhDanh` ở mọi truy vấn tài khoản. Script có thêm 3 nhãn i18n trang Profile; chạy `sqlcmd` có `-f 65001`.
- Máy chủ phải là bản 20/11; nếu chưa chép gói 20/11 thì chạy thêm `sql/dich-tieng-anh-san-pham-ocop.sql` của gói đó (dll gói này đã gồm sửa lỗi 20/11).
- Thư mục publish: `D:\2026\CanThoPublish_20261130`. Từ 20/11 đổi mã nguồn, view (biên dịch vào `TechExchangeApp.dll`) và file mẫu hợp đồng.

## Kiểm tra trên máy local

- Build Release đạt; 131 unit test đạt (gồm `EContractSigningServiceTests`: tắt tham số giữ LocalSigner, bật thì khóa PDF, thiếu MST/CCCD không gọi eContract, timeout tạo không cho gửi lại, đã ký thì tải PDF và hoàn thành Bước 7 một lần; `SignaturePlacementServiceTests`: khối ký bị ngắt trang, mẫu mới không ngắt).
- Chạy thử local 30/11 (tài khoản `vht_buyer01`, dự án thử nghiệm 3047, đã trả dữ liệu về như cũ): Profile lưu MST/CCCD; tham số tắt thì Bước 7 vẫn LocalSigner; bật thì hợp đồng chốt mới khóa PDF, hiện màn hình eContract, đường ký cũ bị chặn. DB local đã chạy script `add-users-sodinhdanh.sql`.
- Ký thử LocalSigner local 30/11 (USB Token Vina-CA, chứng thư SmartSign): chữ ký PKCS#7 nhúng PDF hợp lệ, phủ toàn văn bản; hợp đồng 22 mẫu cũ nên ô ký vẫn ở chân trang 4. Đã trả dữ liệu dự án 3047 về như cũ.
- 135 unit test đạt (thêm `ContractTemplateSelectionTests`, test vị trí ô ký chạy cho cả 2 mẫu).
- Chưa thử nút "Gửi & phát hành" và chưa thử với eContract thật.

## Kiểm tra trên mekongx.vn (30/11, chỉ xem, không lưu/ký)

- `/health` → `Healthy`.
- Đăng nhập `vht_buyer01`, `/Account/Profile` có ô "Mã số thuế / Số CCCD"; nhãn, gợi ý, hướng dẫn đúng dấu tiếng Việt (script đã chạy với `-f 65001`).
- Hai mẫu trên máy chủ: `/templates/contract_chuyen_giao_cong_nghe.html` là bản mới (khối ký dạng bảng, `sign-keep`); `/templates/contract_chuyen_giao_cong_nghe_econtract.html` có, đúng nội dung ký số trên eContract.
- `ECONTRACT_ENABLED` vẫn để `0`: hợp đồng vẫn ký bằng LocalSigner.
- Chưa xem được Bước 7 trên máy chủ: 4 dự án của `vht_buyer01` (VHT2-SP-01, VHT2-SP-02, "hệ thống xử lý nước", "THỬ NGHIỆM eContract MX-1") mới ở Bước 3–4. Cần tài khoản bên mua/bán của dự án đã tới Bước 7 để xem.
- `/en/Account/Profile` trả 404 (trang hồ sơ chưa có bản tiếng Anh từ trước, không do gói này).

## Còn tồn trước khi bật `ECONTRACT_ENABLED = 1`

- Thử thật với MobiFone (Giai đoạn 0, `docs/KichBan_Test_EContract_Mekongx.md`): loại bên tham gia đối tác tổ chức đang để `type = 2` chưa kiểm chứng; gốc tọa độ ô ký.
- PDF tải lên không có dòng "Đại diện Bên A/B" chưa gửi được (chưa có giao diện chọn vùng ký tay).
- Kiểm tra máy chủ đã có bảng `EContractRecipients`, `EContractFields`, `EContractOperations` (script `add-econtract-columns.sql`).
- Hợp đồng đã soạn bằng mẫu cũ: ô ký LocalSigner vẫn đặt dưới dòng "ĐẠI DIỆN BÊN A/B" nên có thể rơi ở chân trang trước tên người ký (chữ ký vẫn hợp lệ). Muốn sửa phải đổi `PdfSigningService` (luồng đang chạy) — chưa làm, cần hỏi trước.
