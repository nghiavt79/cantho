# Kế hoạch xử lý phản hồi sau đào tạo – Sàn mekongx.vn

- Nguồn: `Bang-theo-doi-loi-mekongx.xlsx` + `Anh-khoanh-loi-mekongx.pdf` (khách chụp 30/11/2026, gửi sau buổi đào tạo của anh Hùng).
- Tổng: 56 mục – L01–L23 (lỗi có ảnh), K01–K05 (kỹ thuật), H01–H19 (câu cần chốt), PL01–PL05 (pháp lý).
- Mốc: P1 xong hoặc có câu trả lời trước lễ ra mắt (dự kiến trước 10/12/2026); P2 trong 1 tháng; P3 nâng cấp sau.
- Lưu ý: nguyên nhân dưới đây đối chiếu trên code và CSDL **local**; số liệu trên máy chủ mekongx cần kiểm lại trước khi sửa.

## 1. Nguyên nhân đã xác định trong code

| Mã | Nguyên nhân | Hướng sửa |
|---|---|---|
| L03 | Chỉ mục toàn văn `FTC_SearchIndex` bật phân biệt dấu (`accent_sensitivity = 1`); cột `RemovedUnicode` trống 4.527/4.527 dòng | Tắt phân biệt dấu + điền `RemovedUnicode` (đ→d), dựng lại chỉ mục; bảo đảm luồng đánh chỉ mục điền cột này |
| L08 | `HomeController.BuildStatsAsync` lấy max(số thật, "số sàn" trong `wwwroot/js/hero-stats-data.json`); ô "Nhà khoa học" và "Chuyên gia tư vấn" dùng chung một số | Bỏ số sàn, dùng số đếm thật (Chuyên gia = NhaTuVan, đối tác = NhaCungUng đã duyệt) |
| L04, L05 | Tham số `PRIVACY_POLICY_URL` trống → ô đồng ý không có link; `Home/Privacy` là trang mẫu tiếng Anh; đăng ký chưa có CAPTCHA | Dựng trang chính sách, gán tham số, link ở chân trang; dùng lại CAPTCHA phép tính của form Góp ý cho đăng ký |
| L06 | Form liên hệ chưa gắn `_ConsentCheckbox` | Thêm ô đồng ý, bắt buộc tích mới gửi được |
| L16 | `Views/Shared/_ContentUtilities.cshtml`, `_ReportViolationModal.cshtml` ghi "Bao cao vi pham", "In bai"; sao vàng khi 0 đánh giá | Sửa chữ có dấu; 0 đánh giá thì sao xám |
| L21 | `Views/Ocop/Detail.cshtml` hiện nhãn "Đã xác thực" vô điều kiện | Chỉ hiện khi có mã truy xuất/chứng nhận |
| K05 | Code đã tắt `AddServerHeader`, IIS vẫn gửi phiên bản | Chỉnh `web.config` (removeServerHeader, X-Powered-By), siết CSP |
| H05 | 2FA CMS đã có, đang tắt (`CMS_MFA_ENABLED = 0`) | Bật trên máy chủ |

## 2. Phân nhóm công việc

### Nhóm A – Sửa code (bên mình)

| Ưu tiên | Mã |
|---|---|
| P1 | L03, L04, L05, L06, L08, L13 (robots.txt, sitemap.xml), L16, L21, L22 (khung chân trang), K03 (tên tab), K05, H05 (bật 2FA) |
| P2 | L10 (gỡ/giữ biểu tượng EMC theo câu trả lời), L11 (tin tìm mua tự hết hạn), L17 (bảng giá trên điện thoại), L18 (định dạng ngày dd/MM/yyyy), K01 (nén ảnh, lazy load), K02 (Open Graph), L12 (thử 10 câu Trợ lý AI) |
| P3 | K04 (một H1), H14 (thêm trường hồ sơ công nghệ) |

### Nhóm B – Dữ liệu (bên mình viết script, Trung tâm xác nhận trước khi ẩn)

| Mã | Việc |
|---|---|
| L01 | Tìm và ẩn tin tìm mua thử (VHT, "thử", test, người đăng vht_admin) |
| L02 | Lập danh sách nhà cung ứng nghi là dữ liệu thử ("Vận hành thử", "a ă â", ABC…) để Trung tâm xác nhận rồi ẩn |
| L07 | Lọc địa chỉ còn "quận/huyện" (OCOP, nhà cung ứng) để Trung tâm sửa |
| L14, L15 | Danh sách OCOP thiếu ảnh, chuyên gia thiếu ảnh/mô tả |
| L09, L19, L20, L23 | Trung tâm soạn nội dung (FAQ, mô tả, phân loại, quy chế) – bên mình nhập vào CMS |

### Nhóm C – Trả lời bằng văn bản

- Bên mình soạn theo chức năng code thực có, dẫn số liệu thật: H01–H05, H07 (pentest MobiFone 10/2026, ATTT cấp 2), H10–H11, H13–H19 (H19: VR = triển lãm 3D).
- Cần MobiFone/pháp chế trả lời: H06 (sao lưu, khôi phục), H08 (quyền sở hữu, bảo hành), H12 (phí), PL01–PL05.

## 3. Lịch thực hiện

| Thời gian | Việc |
|---|---|
| 02–05/12 | Sửa code P1, chạy script làm sạch dữ liệu trên local; gửi khách danh sách cần xác nhận (L02, L07, L14, L15) |
| 05–07/12 | Đóng gói deploy chỉ file thay đổi, đưa lên mekongx; nghiệm thu theo cột "Cách nghiệm thu", điền kết quả vào Excel |
| 08/12 | Gửi bảng trả lời H/PL |
| Sau ra mắt (trong tháng 12) | Các mục P2, P3 |

## 4. Cần khách cung cấp

1. Nội dung chính sách bảo vệ dữ liệu cá nhân (L04).
2. Thông tin cơ quan chủ quản, người chịu trách nhiệm nội dung cho chân trang (L22).
3. Xác nhận sàn đã đăng ký giám sát EMC chưa (L10).
4. Danh sách nhà cung ứng, chuyên gia đã được chủ đơn vị xác nhận (L02, L15).
