# Cập nhật mekongx.vn 01/12/2026: thống kê truy cập ở chân trang, sửa SiteId khi đăng ký

Gói `deploy-mekongx-2026-12-01.zip` (tại gốc worktree `online-visitor-count-c62035`). **Đã lên máy chủ** 01/12 (xem mục "Kiểm tra trên mekongx.vn").

## Thay đổi

- Chân trang (footer) thêm khối "Thống kê truy cập" theo yêu cầu khách: Đang online, Hôm nay, 7 ngày qua, 30 ngày qua, Tổng lượt truy cập, kèm dòng "Cập nhật lúc …".
  - Đang online: số người (IP + trình duyệt) mở trang trong 5 phút gần nhất. Chỉ giữ trong bộ nhớ, **không có bảng**; khởi động lại app thì đếm lại từ 0.
  - Các số còn lại: lượt xem trang từ bảng `SiteVisitDaily` (cùng nguồn CMS > Thống kê) cộng phần đang chờ ghi; lưu tạm 60 giây. Không đọc được bảng thì ẩn khối, trang vẫn chạy.
  - Ban đầu làm "Tuần này" (từ thứ Hai) / "Trong tháng"; đầu tháng tuần lớn hơn tháng (01/12: tuần 20, tháng 3) nên đổi sang 7 ngày qua / 30 ngày qua để luôn Hôm nay ≤ 7 ngày ≤ 30 ngày ≤ Tổng.
  - Máy tính 5 ô một hàng; điện thoại 2 cột, ô Tổng cả hàng. Trang `/en/` hiện tiếng Anh (chữ viết trong view, không thêm khóa `UiTranslations`).
  - Hướng dẫn CMS (mục Thống kê) thêm giải thích cách tính.
- Sửa lỗi người đăng ký từ website không hiện trong CMS > Quản lý người dùng: `Register`/`RegisterAjax` chưa gán `SiteId` (CMS lọc theo `AppSettings:SiteId` = 1). Nay gán `SiteId` khi tạo tài khoản. Tài khoản cũ: người dùng đã `UPDATE SiteId = 1` trực tiếp trên CSDL máy chủ 01/12, nên gói không kèm script (`Scripts/backfill-users-siteid-2026-12-01.sql` vẫn để trong repo nếu cần).
- Commit: footer `d504b42`, `eb75258` (nhánh `claude/online-visitor-count-c62035`); SiteId `96163b7` (nhánh `claude/registered-user-cms-admin-display-3109e3`); script `a6ae73f` trên nhánh build.

## Gói

- **Build từ nhánh local `claude/deploy-mekongx-2026-12-01`** = nhánh eContract `claude/sgdcnsigner-mobiphone-signing-857f9c` (bản 30/11 đang chạy trên máy chủ, chưa gộp `master`) + các commit trên. Build từ `master` hoặc nhánh footer sẽ **mất eContract**. Gói sau phải build từ nhánh có đủ cả hai (hoặc `master` sau khi gộp).
- Gồm `app/TechExchangeApp.dll`, `app/wwwroot/css/home-redesign.css`, `HUONG_DAN.txt`. Không SQL (bảng `SiteVisitDaily` đã tạo từ gói 25/10), không đổi `appsettings.json`.
- Thư mục publish: `D:\2026\CanThoPublish_20261201`. So với `CanThoPublish_20261130` chỉ khác `TechExchangeApp.dll` và `home-redesign.css`; 2 file mẫu hợp đồng chỉ khác ký tự xuống dòng (CRLF/LF) nên không đưa vào gói.
- Máy chủ phải là bản 30/11.

## Kiểm tra trên máy local

- Build Release đạt; DLL có cả `EContractSigningService` và khối thống kê.
- Chạy local 01/12: khối hiện đúng ở máy tính và điện thoại, tiếng Việt và tiếng Anh; số liệu Hôm nay 5 ≤ 7 ngày 22 ≤ 30 ngày 107 ≤ Tổng 241, tăng khi mở thêm trang.
- Chưa thử đăng ký tài khoản mới trên local với bản sửa SiteId.

## Kiểm tra trên mekongx.vn (01/12 lúc 03:47, chỉ xem)

- `/health` → `Healthy`.
- Trang chủ: khối "THỐNG KÊ TRUY CẬP" hiện đủ 5 ô: Đang online 2, Hôm nay 652, 7 ngày qua 9.655, 30 ngày qua 26.473, Tổng 30.923 (thứ tự hợp lý).
- `/en`: khối "VISITOR STATISTICS", nhãn tiếng Anh, số dạng 9,656.
- Lưu ý: "Hôm nay" đã 652 lượt lúc 03:47 sáng, khả năng có bot không khai báo trong User-Agent. Theo dõi thêm; nếu cần thì lọc bot kỹ hơn trong `SiteVisitCounter.ShouldCount`.
- Chưa kiểm tra: đăng ký thử 1 tài khoản → hiện ngay trong CMS > Quản lý người dùng; `SELECT COUNT(*) FROM Users WHERE SiteId IS NULL AND Domain = 'mekongx.vn';` → 0.
