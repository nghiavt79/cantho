# Kết quả sửa lỗi P1 theo phản hồi sau đào tạo (02/12/2026)

Phạm vi: sửa code, chạy thử trên máy local (CSDL `TechExchangeNew` local), đóng gói cập nhật cho mekongx.vn.
Gói: `D:\2026\CanTho\deploy-mekongx-2026-12-02.zip` – **đã lên mekongx.vn ngày 03/12/2026.**

**Kiểm trên mekongx.vn (03/12/2026):** đạt L03, L04, L05, L06, L08, L13, L16, L17, L18, L21, L22, K03 (Google Sheet → "Chờ nghiệm thu"); L10 phần code đã lên, chờ xác nhận mã 271. **Chưa đạt lần kiểm đầu:** L01, L02, L14 – lần chạy 2 của script gộp không áp dụng; đã thay bằng script áp dụng thẳng `Scripts/an-du-lieu-thu-va-ocop-chua-anh.sql` (gói `deploy-mekongx-2026-12-03.zip`), chạy trên máy chủ 03/12/2026. **Kiểm lại:** L01 đạt (tìm "VHT" ra 0, tin VHT2-NC-01 báo 404), L14 đạt (/ocop không còn "NO IMAGE", trang chủ 12 OCOP), L02 đã ẩn 2 hồ sơ "Vận hành thử" (còn 82 nhà cung ứng) – nhóm nghi ngờ chờ Trung tâm xác nhận. K05 vẫn trả `Server: Microsoft-IIS/10.0` (bước `web.config` chưa làm).

**L02, L10 (03/12/2026, gói `deploy-mekongx-2026-12-03b.zip`, script `Scripts/an-ncc-thu-va-go-emc.sql`):** ẩn thêm 4 nhà cung ứng thử 8956 "Công ty TNHH Huy Đức Lâm", 8958 "CÔNG TY TNHH DỊCH VỤ THƯƠNG MẠI ABC", 8959 "Công ty a ă â", 17930 "Nhà cung cấp bán 2" (kèm sản phẩm); sàn còn 78 nhà cung ứng, trang chủ khớp. Sàn chưa đăng ký EMC → để trống `EMC_SITE_ID`, trang không còn nạp EMC, biểu tượng đã gỡ. Đã kiểm trên mekongx.vn: đạt → Google Sheet L02, L10 "Chờ nghiệm thu".

## 1. Kết quả từng mục

| Mã | Đã làm | Kiểm trên local |
|---|---|---|
| L03 | Tắt phân biệt dấu chỉ mục toàn văn, điền cột không dấu (đ→d), trigger tự điền cho dữ liệu mới – phần 1 script | Đạt: gao = gạo = 221; may say = máy sấy = 191; xu ly nuoc thai = xử lý nước thải = 169 (trước: 1/221, 10/185, 0/97) |
| L08 | Trang chủ chỉ hiện số đếm thật: Công nghệ-thiết bị-TSTT, Sản phẩm OCOP, Chuyên gia tư vấn, Nhà cung ứng (bỏ số "sàn" và ô trùng) | Đạt: 4.314 / 20 / 11 / 76 trên local |
| L04 | Trang "Chính sách bảo vệ dữ liệu cá nhân" (bản **dự thảo**) – phần 2 script; /Home/Privacy chuyển tới trang này | Đạt: trang mở được, liên kết ở chân trang, form đăng ký, form liên hệ |
| L05 | Liên kết điều khoản ở ô đồng ý; thêm câu kiểm tra (phép tính) cho cả trang đăng ký và hộp đăng ký nhanh | Đạt: câu sai/thiếu bị chặn, câu đúng đi tiếp |
| L06 | Form liên hệ thêm ô đồng ý xử lý dữ liệu, kiểm cả phía máy chủ | Đạt: không tích ô thì không gửi được |
| L13 | Sinh tự động /robots.txt và /sitemap.xml | Đạt: sitemap 4.482 đường dẫn, mẫu thử trả 200 |
| L16 | Sản phẩm 0 đánh giá hiện sao xám; chữ gợi ý và hộp báo cáo vi phạm có dấu (bản EN có tiếng Anh) | Đạt |
| L21 | Đổi nhãn "Đã xác thực nguồn gốc" → "Thông tin truy xuất nguồn gốc"; bỏ lời hứa "ngày đóng gói" – phần 3 script | Đạt. Bổ sung 07/12: /ocop còn hứa "xác thực chứng nhận chất lượng", "Đối chiếu chứng nhận OCOP, VietGAP" → đổi lời câu giới thiệu và bước 3 ("Kết nối đơn vị sản xuất"), script `Scripts/sua-loi-hua-chung-nhan-ocop.sql` (chạy với `-f 65001`, khởi động lại ứng dụng); đã chạy local, **chưa chạy trên mekongx** |
| L22 | Chân trang hiện cơ quan chủ quản, đơn vị quản lý, người chịu trách nhiệm, giấy phép (sửa trong CMS > Tham số, nhóm GIAO DIEN) | Đạt (2 dòng đầu đã điền sẵn, 2 dòng sau chờ thông tin) |
| L17 | Bảng giá nhiều gói (vd MISA eShop): trên điện thoại mỗi gói thành một thẻ (tên gói, mô tả, giá); máy tính giữ dạng bảng | Đạt (giả lập màn hình 375px) |
| L18 | Trang tin, diễn đàn ghi ngày theo ngày/tháng/năm (trước là tháng/ngày/năm) | Đạt: /tin-su-kien ghi 18/07/2026 |
| L10 | Biểu tượng "Đã kết nối EMC" do script EMC tự hiển thị theo mã site 271 (EMC nhận dữ liệu, trả 204; từ phía sàn không xác minh được 271 là mã đăng ký của mekongx). Chuyển mã thành tham số `EMC_SITE_ID` (mặc định 271); để trống thì không nạp EMC, không hiện biểu tượng | Đạt: có mã → nạp EMC như cũ; để trống → không nạp |
| K03 | Tên tab cho Giới thiệu, Quy định chung, Tìm đối tác | Đạt |
| L01, L02 | Phần 5 script: nhóm chắc chắn thử (VHT, vận hành thử, vht_*) ẩn ở lần chạy 2 (`ThucHien = 1`), có sao lưu; nhóm nghi ngờ chỉ liệt kê | Đã thử đường ẩn bằng dữ liệu giả rồi xóa. CSDL local không có dữ liệu VHT → phải chạy trên máy chủ |
| L14 | Phần 6 script: OCOP đang xuất bản chưa có ảnh chuyển sang "Trả về" (cả bản tiếng Anh), có sao lưu; bổ sung ảnh xong thì xuất bản lại | Thử lần 2 trong giao dịch rồi hoàn tác: 8 sản phẩm + 8 bản tiếng Anh |
| L07, L14, L15 | Phần 4 script xuất danh sách cho Trung tâm rà | Local: 34 NCC còn quận/huyện, 8 OCOP thiếu ảnh, 11 chuyên gia thiếu mục kinh nghiệm |
| K05 | Không sửa code (code đã tắt tiêu đề Server); phần IIS chỉnh trên máy chủ – bước 8 | — |
| H05 | Chức năng có sẵn, bật trên máy chủ – bước 9 | — |

Bản Release trong gói đã chạy thử trên local: /health, tìm kiếm, trang chủ, chân trang, /Home/Privacy, robots, sitemap, câu kiểm tra đăng ký đều đạt.

## 2. Việc cần Trung tâm/pháp chế

1. Duyệt câu chữ trang chính sách dữ liệu cá nhân (dự thảo trong script, chưa ghi số hiệu văn bản luật; sau khi lên có thể sửa ở CMS > Menu). Bản tiếng Anh của trang tạm hiện nội dung tiếng Việt vì chưa có bản dịch.
2. Xác nhận cơ quan chủ quản ("Sở Khoa học và Công nghệ thành phố Cần Thơ"), cho tên người chịu trách nhiệm nội dung, số giấy phép nếu có.
3. Xác nhận danh sách nhóm nghi ngờ (L02) và danh sách L07/L14/L15 sau khi chạy trên máy chủ.

## 3. Gói cập nhật và các bước trên máy chủ

Trong gói: `app\TechExchangeApp.dll`, `app\wwwroot\css\home-redesign.css`, `app\wwwroot\css\site.css`, `app\wwwroot\js\auth-modals.js`, `app\wwwroot\js\site.js`, 1 script `sql\cap-nhat-phan-hoi-dao-tao.sql` (gộp 6 phần, chạy 2 lần), `HUONG_DAN.txt` (lệnh chi tiết, kiểm tra, quay lại bản cũ). Máy chủ phải đang chạy gói 01/12; không đổi `appsettings.json`.

1. Sao lưu CSDL và 5 tệp sẽ thay.
2. Dừng app pool.
3. Chạy script lần 1 (nguyên bản, `ThucHien = 0`, có `-f 65001 -I`): áp dụng phần 1–3, liệt kê phần 4–6 ra `ket-qua-lan-1.txt`; gửi danh sách phần 4 và nhóm B phần 5 cho Trung tâm.
4. Chép đè 5 tệp.
5. Chạy lại app pool.
6. Chờ chỉ mục tìm kiếm dựng lại xong (`PopulateStatus = 0`).
7. Chạy script lần 2: sửa dòng đầu file thành `SELECT CAST(1 AS BIT) AS ThucHien INTO #CauHinh;` → ẩn dữ liệu thử nhóm A (L01, L02) và trả về OCOP chưa có ảnh (L14), có sao lưu.
8. (Tùy chọn, K05) Thêm vào `<system.webServer>` của `web.config` (sao lưu trước; IIS cũ báo 500 thì bỏ dòng `<security>`):
   ```xml
   <security><requestFiltering removeServerHeader="true" /></security>
   <httpProtocol><customHeaders><remove name="X-Powered-By" /></customHeaders></httpProtocol>
   ```
9. (Tùy chọn, H05) Thử gửi thư OTP được, rồi đặt `CMS_MFA_ENABLED = 1`.
10. Nghiệm thu theo cột "Cách nghiệm thu" trong bảng của khách, điền kết quả.

## 4. Việc còn lại của bên mình

**Đưa lên sàn (P1, hạn 07/12/2026)**
- Chép gói 02/12 lên mekongx, chạy script 2 lần: lần 1 áp dụng phần 1–3 và xuất danh sách gửi Trung tâm (nhóm nghi ngờ L02, L07, L14, L15); lần 2 ẩn dữ liệu thử (L01, L02) và tạm ẩn OCOP chưa có ảnh (L14).
- Ẩn phiên bản IIS (K05), bật xác thực hai lớp CMS (H05), khai báo Google Search Console (L13).
- Sau khi lên sàn: chuyển trạng thái trong bảng của khách sang "Chờ nghiệm thu"; push và gộp code vào master.

**P1 chưa làm**
- L10 – đã làm phần code (tham số `EMC_SITE_ID`); còn chờ MobiFone/Trung tâm xác nhận mã 271 có đúng là mã đăng ký của mekongx.vn: đúng thì giữ, sai thì sửa mã hoặc để trống tham số.
- Văn bản trả lời câu cần chốt phần đội web: H01, H02, H03, H06, H07, H08, H18 (hạn 08/12/2026). H05 mới có ghi chú trong bảng, chưa thành văn bản.

**P2/P3 (sau ra mắt)**
- Sửa code: L11 (tin tìm mua tự hết hạn – bảng đã có cột `HanTiepNhan`), K01 (nén ảnh, tải khi cuộn tới), K02 (thẻ chia sẻ Zalo/Facebook), K04 (một H1), K05 phần siết CSP, H14 (trường hồ sơ công nghệ).
- Khác: L12 (thử 10 câu Trợ lý AI); trả lời H04, H11, H16, H17, H19; L19, L20 làm cùng Trung tâm.

**Không thuộc bên mình:** Trung tâm soạn FAQ (L09), quy chế (L23), sửa địa chỉ/ảnh/hồ sơ chuyên gia; pháp chế trả lời PL01–PL05.
