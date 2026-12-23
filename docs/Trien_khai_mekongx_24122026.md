# Cập nhật mekongx.vn – 24/12/2026

Xử lý ý thứ 3 trong file khách gửi (`Yeucauchinhsua_20261222.docx`). Hai ý đầu xem `Trien_khai_mekongx_23122026.md`.
Trạng thái: **đã chạy trên mekongx.vn** (gói 24/12 và gói bổ sung 24b). Code: `master` tại `b412ac1`, gồm `64cf6ee` và `b412ac1`, đã push GitHub.

## 1. Yêu cầu của khách và kết quả

| Yêu cầu | Kết quả |
|---|---|
| Bước Đàm phán thương mại: không chọn tư vấn viên thì không cần tư vấn viên duyệt mới qua bước | **Đã làm.** Hồ sơ không có tư vấn viên chỉ cần bên mua và bên bán duyệt. Hồ sơ có tư vấn viên vẫn cần đủ 3 bên. |

Trước đây hệ thống luôn đòi đủ 3 bên, nên hồ sơ không có tư vấn viên không chốt được hợp đồng.

## 2. Các thay đổi

**Quy tắc duyệt hợp đồng** (`ContractApprovalService.GetRequiredRolesAsync`)
- Luôn cần bên mua và bên bán.
- Cần thêm tư vấn viên khi hồ sơ có tư vấn viên đang hoạt động và tài khoản còn tồn tại.
- Không tính tư vấn viên đã gỡ khỏi hồ sơ (`64cf6ee`) hoặc đã bị xóa tài khoản (`b412ac1`). Trường hợp sau gặp ở một số hồ sơ cũ, ví dụ 1027.
- Khi đủ các bên duyệt, bên mua vẫn phải bấm chốt hợp đồng thì mới sang bước ký.

**Màn hình**
- Khung phê duyệt ghi "Phê duyệt (2 bên)" hoặc "Phê duyệt (3 bên)" theo hồ sơ; không có tư vấn viên thì ẩn dòng Tư vấn.
- Các câu nhắc ghi cứng "3 bên" đổi thành "các bên". Một câu nằm trong bảng `UiTranslations` nên phải chạy script.

**Hướng dẫn CMS:** thêm một dòng về quy tắc duyệt ở mục "Ký bằng mã OTP".

File: `Services/ContractApprovalService.cs`, `Services/ContractService.cs`, `Interfaces/IContractApprovalService.cs`, `Controllers/ContractController.cs`, `Views/Project/Steps/_Step6.cshtml`, `_Step7.cshtml`, `_Step7EContract.cshtml`, `Views/Contract/Index.cshtml`, `Areas/Cms/Views/HuongDanCms/Index.cshtml`, `Localization/ui.json`, `Scripts/update-text-duyet-hop-dong-cac-ben.sql`.

## 3. Gói triển khai

Để ở thư mục gốc repo, không đưa vào git. Không đổi `web.config`, `appsettings.json`, `wwwroot`.

| Gói | Nội dung | Build từ |
|---|---|---|
| `deploy-mekongx-2026-12-24.zip` | `TechExchangeApp.dll`, script `cap-nhat-2026-12-24.sql` (sửa một câu nhắc) | `64cf6ee` |
| `deploy-mekongx-2026-12-24b.zip` | `TechExchangeApp.dll` | `b412ac1` |

Bản build để so sánh cho lần đóng gói sau: `D:\2026\CanThoPublish_20261224b`.

## 4. Đã kiểm tra

**Trên máy local**
- 182 bài kiểm thử đều đạt, trong đó 4 bài mới cho quy tắc duyệt.
- Hồ sơ không có tư vấn viên: chưa đủ hai bên thì không chốt được; đủ hai bên thì chốt được và mở bước ký. Phần duyệt của bên bán ghi thẳng vào CSDL, chưa bấm bằng tài khoản bên bán.

**Trên mekongx.vn** (tài khoản quản trị, chỉ xem)
- `/health` Healthy; hướng dẫn CMS có dòng mới; câu nhắc trong CSDL đã đổi.

| Hồ sơ | Trường hợp | Khung phê duyệt |
|---|---|---|
| 9532 | Không có tư vấn viên | 2 bên |
| 1027 | Tư vấn viên đã bị xóa tài khoản | 2 bên (trước gói 24b là 3 bên) |
| 9556 | Có tư vấn viên | 3 bên |

## 5. Còn phải làm

- [ ] Duyệt và chốt thật một hồ sơ không có tư vấn viên trên mekongx, bằng tài khoản bên mua và bên bán.
- [ ] Sửa khung "Lịch sử phiên bản" của hợp đồng: số phiên bản đang hiện thành chữ `v@v.VersionNumber` (lỗi hiển thị có từ trước, không ảnh hưởng việc duyệt và ký).
- [ ] Hai việc ký thử còn lại ở mục 5 của `Trien_khai_mekongx_23122026.md`.
