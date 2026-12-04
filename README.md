# GlowRelay

GlowRelay là ứng dụng Windows để đồng bộ LED RGB và ARGB trên mainboard, RAM, quạt và hub tương thích. Một hồ sơ có thể dùng nhiều nguồn điều khiển để đồng bộ thiết bị khác hãng.

![Giao diện GlowRelay](preview/GlowRelay.png)

## Cài đặt nhanh

1. Tải và chạy [GlowRelay-Setup.exe](GlowRelay-Setup.exe) trên Windows 10 hoặc Windows 11 x64 có .NET Framework 4.8. Bộ cài tạo shortcut **GlowRelay** ngoài Desktop.
2. Mở GlowRelay và nhấn **Quét lại** nếu vừa cắm thêm thiết bị hoặc vừa bật OpenRGB SDK.
3. Bật các thiết bị muốn đồng bộ, chọn màu hoặc hiệu ứng rồi nhấn **Lưu**.

Có thể dùng [GlowRelay.msi](GlowRelay.msi) để cài bằng Windows Installer hoặc chạy [GlowRelay.exe](GlowRelay.exe) trực tiếp ở chế độ portable. Mục **Cài đặt → Khởi động ẩn cùng Windows** quản lý việc mở GlowRelay trong khay hệ thống khi đăng nhập.

## Thiết bị tương thích

| Nguồn điều khiển | Thiết bị và yêu cầu |
| --- | --- |
| Windows Dynamic Lighting | Thiết bị mà Windows nhận qua HID LampArray. Trên Windows 11, bộ cài đăng ký GlowRelay để Windows có thể cấp quyền điều khiển đèn khi app chạy nền. |
| Điều khiển trực tiếp | Mainboard và đầu ra ARGB có bộ điều khiển IT5711 tương thích. |
| OpenRGB SDK | Thiết bị mà OpenRGB nhận được, gồm một số mainboard, RAM và hub ARGB của nhiều hãng. GlowRelay có sẵn mã kết nối SDK. OpenRGB chạy riêng và cung cấp dữ liệu qua `127.0.0.1:6742` với SDK protocol 6. RAM dùng SMBus có thể cần driver PawnIO để OpenRGB truy cập. |
| ENE HAL | Đường tương thích tùy chọn cho RAM khi máy đã có runtime ENE. Chọn **Cài đặt → RAM qua Windows hoặc OpenRGB** để dùng các nguồn này cho RAM. |

Mỗi model cần một kênh LED được nguồn điều khiển hỗ trợ. Quạt cắm vào đầu ARGB thụ động dùng kênh LED của mainboard hoặc hub. Nhóm **Quạt và ARGB** hiển thị các đầu ra và hub mà bộ điều khiển báo cáo. [Microsoft Dynamic Lighting](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/lighting-dynamic-lamparray) · [Thiết bị OpenRGB hỗ trợ](https://openrgb.org/releases.html) · [PawnIO](https://pawnio.eu/)

## Tính năng

- 17 chế độ ánh sáng, gồm hiệu ứng tĩnh, động, theo âm thanh, màn hình và nhiệt độ.
- Hồ sơ cho từng cách bố trí. Có thể đặt màu riêng, chỉnh hướng hiệu ứng và cân bằng kênh màu theo thiết bị.
- Sơ đồ LED để đặt tên và sắp xếp thiết bị. Công cụ thử đỏ, xanh lá và xanh dương cho thiết bị hoặc vùng LED tương thích.
- Chẩn đoán theo thiết bị, có nút **Sao chép chẩn đoán** để chia sẻ đường điều khiển và mã lỗi ghi LED.

## Khi chưa đổi được màu

- **RAM hoặc hub chỉ xuất hiện trong OpenRGB.** Bật **SDK Server** trong OpenRGB rồi nhấn **Quét lại** ở GlowRelay. Khi cần điều khiển ngay sau khi đăng nhập, OpenRGB SDK cũng cần chạy.
- **Windows báo thiết bị đang bận.** Kiểm tra thứ tự ưu tiên của GlowRelay trong **Cài đặt → Cá nhân hóa → Ánh sáng động → Điều khiển ánh sáng nền** trên Windows 11.
- **GlowRelay báo chưa tìm thấy kênh LED.** Mở **Cài đặt → Chẩn đoán phần cứng → Sao chép chẩn đoán** để lấy model và trạng thái của từng nguồn.

Đọc thêm [hướng dẫn sử dụng và build](docs/GLOWRELAY.md), [cấu trúc dự án](docs/STRUCTURE.md) và [kết quả audit phần cứng](docs/AUDIT.md).
