# LocalSigner không nhận driver USB Token (01/12/2026)

## Hiện tượng

Máy khách chạy LocalSigner báo lặp lại:

```
fail: TechExchange.LocalSigner.Services.TokenService[0]
      No PKCS#11 driver found
warn: TechExchange.LocalSigner.Services.TokenMonitorService[0]
      No PKCS#11 driver found yet. Please install the USB Token driver (VNPT-CA / eToken) and replug the device.
```

## Nguyên nhân

- LocalSigner chỉ thử lần lượt các đường dẫn ghi cứng trong `appsettings.json` (`Pkcs11:DriverPaths`), có file nào thì nạp file đó. Tự dò lại 3 giây/lần nên cài driver xong không cần khởi động lại.
- Máy khách lúc đầu chưa cài driver Vina-CA. Cài xong thì driver là **`Vina-CAv6.dll`**, trong khi cấu hình chỉ có `Vina-CAv5.dll`.
- Sau khi cài driver và chạy LocalSigner, `/health` trên máy khách báo `driverLoaded` với `Vina-CAv6.dll`, chạy được. Bản zip gốc không có v6, nên nhiều khả năng `appsettings.json` trên máy khách đã được sửa tay.
- Có lúc `localhost:15800/health` báo `ERR_CONNECTION_REFUSED`: chỉ là LocalSigner chưa chạy hoặc cửa sổ đã bị đóng, không liên quan driver.

## Đối chiếu cấu hình

| | Mã nguồn `TechExchange.LocalSigner/appsettings.json` | Zip trên mekongx `/Uploads/TechExchange.LocalSigner.zip` |
|---|---|---|
| Vina-CA | `Vina-CAv5.dll` | `Vina-CAv5.dll` |
| Vina-CAv6 | không có | không có |
| Đường dẫn driver | 20 (VNPT, eToken, ePass, ACOS, Viettel, Bkav, SafeNet) | 7 (Vina-CA, VNPT, eToken) |
| AllowedOrigins | localhost, techport.vn — **không có mekongx.vn** | localhost, `https://mekongx.vn`, `https://www.mekongx.vn` |
| Tên exe | `TechExchange.LocalSigner` | `TechMart.LocalSigner.exe` (self-contained, ~100 MB, không cần cài .NET) |

- Không chép bản chạy từ mã nguồn sang máy khách: thiếu origin mekongx.vn, trình duyệt sẽ chặn khi ký.
- LocalSigner chạy 64-bit: bản `SysWOW64\Vina-CAv5.dll` (32-bit) luôn báo "Unable to load 32-bit unmanaged library", nạp được bản `System32`.

## Hướng dẫn máy khách

1. Cài phần mềm driver của hãng token (bộ cài Vina-CA, không chỉ chép file dll).
2. Tải zip ở Bước 7 trên mekongx ("Tải xuống (.zip)"), giải nén ra thư mục cố định (vd. `C:\LocalSigner`), không chạy trong zip.
3. Chạy `TechMart.LocalSigner.exe`, để cửa sổ mở trong lúc ký. Windows chặn thì "More info" → "Run anyway".
4. Cắm token, mở `http://localhost:15800/health`: cần `"driverLoaded":true` và `"tokenDetected":true`.
5. Vào Bước 7, bấm "Đọc USB Token & Ký".

## Đề xuất (chưa làm, chờ anh quyết)

Cho LocalSigner tự dò driver thay vì danh sách cố định:

1. Dò theo mẫu tên (`Vina-CA*.dll`, `vnpt*p11*.dll`, `*pkcs11*.dll`, `eToken.dll`, `ViettelCA*.dll`, `bkav*p11*.dll`…) trong `System32`, `SysWOW64`, `Program Files`, `Program Files (x86)`.
2. Đọc PE header, bỏ dll 32-bit.
3. Máy có nhiều driver thì chọn driver thấy token đang cắm.
4. Giữ danh sách cũ làm dự phòng.

Sau đó: test, chạy thử token Vina-CA, đóng lại `TechExchange.LocalSigner.zip` (giữ tên `TechMart.LocalSigner.exe`, origin mekongx), đưa vào gói deploy.

Tối thiểu nếu chưa làm tự dò: thêm `Vina-CAv6.dll` (System32/SysWOW64) và các đường dẫn còn thiếu vào `appsettings.json` của zip, đồng bộ origin mekongx vào mã nguồn.
