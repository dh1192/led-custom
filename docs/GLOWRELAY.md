# GlowRelay — Light in Perfect Sync

## Sử dụng

Cài `GlowRelay-Setup.exe` hoặc `GlowRelay.msi` cho tài khoản hiện tại, hoặc mở `GlowRelay.exe` trực tiếp trên Windows x64 có .NET Framework 4.8. Trên Windows 11 có Ánh sáng động, bộ cài đăng ký và kiểm tra định danh GlowRelay để điều khiển LampArray khi chạy nền. Nếu Windows ưu tiên ứng dụng RGB khác, chọn GlowRelay trong **Cài đặt → Cá nhân hóa → Ánh sáng động → Điều khiển ánh sáng nền**. Trên Windows 10, hãy giữ GlowRelay ở cửa sổ đang hoạt động khi dùng LampArray. Bản portable chứa logo, giao diện và thư viện Rust. Khi chạy lần đầu, ứng dụng kiểm tra SHA-256 rồi nạp thư viện từ thư mục tạm của tài khoản. Cấu hình đặt tại `%LOCALAPPDATA%\GlowRelay\state.xml`. Ứng dụng đọc cấu hình MẠCH. cũ khi chưa có cấu hình GlowRelay. [Microsoft LampArray](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/lighting-dynamic-lamparray)

- Chọn **Chuyển động** để mở thư viện 17 hiệu ứng. Ô màu mở bộ chỉnh RGB và màu yêu thích. Ô bên cạnh cho nhập HEX. Phần xem trước dùng chung hàm tính RGB với phần cứng.
- Mở **Sơ đồ LED** để đặt tên thiết bị, kéo vị trí, sắp xếp đường đi, đảo thứ tự hoặc chỉnh màu riêng. **Hiệu chỉnh và kiểm tra** cung cấp hệ số từng kênh, gamma, giới hạn sáng, thứ tự kênh và lệnh sáng thử một địa chỉ. Với một địa chỉ Windows, toàn bộ nhóm dùng chung màu.
- Trong **Thông số nâng cao**, chọn đường chạy theo sơ đồ, kiểu chuyển tiếp và thông số áp dụng cho hiệu ứng. Với **Hiệu ứng tùy chỉnh**, mỗi lớp có vùng LED, màu, hiệu ứng, hai keyframe, hướng, khoảng hoạt động, độ trễ, độ trong đục và phương thức hòa trộn.
- Mở **Hồ sơ** để tạo, đổi tên, sao chép, xóa, nhập hoặc xuất XML. Mở **Cài đặt** để đổi ngôn ngữ, giao diện, tần số cập nhật, tùy chọn khi đăng nhập, khi khóa máy và khi đóng cửa sổ. Khi chạy ở khay, dùng menu khay để mở lại, đổi hồ sơ, đổi độ sáng, bật/tắt LED hoặc thoát.
- **Theo âm thanh** dùng WASAPI loopback và FFT. **Theo màn hình** lấy mẫu màn hình chính bằng GDI rồi thu xuống 32 × 4 điểm. **Theo nhiệt độ** đọc giá trị cao nhất trong các cảm biến CPU/GPU do LibreHardwareMonitor cung cấp qua WMI. Nguồn thiếu hoặc bị từ chối sẽ có thông báo. Ứng dụng không cài phần mềm cảm biến.

## Thiết bị

Mặc định GlowRelay dùng Windows LampArray. Tên, nhà sản xuất, model, số địa chỉ và khoảng cập nhật lấy từ Windows trong phạm vi thiết bị báo cáo. **Cài đặt → Chẩn đoán phần cứng** cho biết kết quả. Máy kiểm tra báo `GIGABYTE Device`, một địa chỉ và khoảng cập nhật tối thiểu 1 ms. Windows để trống trường nhà sản xuất và model. Số fan sau hub và loại đầu cắm 5 V/12 V chưa xác định được qua giao diện này. Quyền điều khiển khi chạy nền phụ thuộc phiên bản Windows và chính sách Dynamic Lighting. [Microsoft LampArray](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/lighting-dynamic-lamparray)

GlowRelay quét các thiết bị Windows công bố qua LampArray và nhận diện IT5711 qua USB. Thiết bị IT5711 có bố trí đã xác minh được tách đầu ra mainboard và ARGB. Các thiết bị IT5711 còn lại dùng một màu chung qua bộ điều khiển. Tên bo mạch đọc từ Windows được hiển thị ngay cả khi chưa tìm thấy kênh LED.

GlowRelay tích hợp mã kết nối SDK và quét OpenRGB trên `127.0.0.1:6742` mỗi lần dò thiết bị. Máy chạy OpenRGB SDK protocol 6 để cung cấp danh sách bổ sung. GlowRelay ghép các thiết bị qua Windows, điều khiển trực tiếp và SDK vào cùng hồ sơ. Khi hai nguồn nhận cùng bộ điều khiển, mặc định dùng đường Windows hoặc trực tiếp. Chọn **Ưu tiên OpenRGB khi trùng thiết bị** nếu muốn đổi nguồn ưu tiên. Trong phần hiệu chỉnh, có thể dùng chế độ do chính bộ điều khiển công bố và đổi số LED ở vùng mà máy chủ cho phép. [Đặc tả giao thức OpenRGB](https://github.com/CalcProgrammer1/OpenRGB/blob/master/Documentation/OpenRGBSDK.md)

GlowRelay quét RAM RGB riêng với mainboard. Nếu Windows và ENE HAL chưa cung cấp kênh LED RAM, GlowRelay có thể lấy riêng thiết bị RAM từ OpenRGB SDK. Mainboard và quạt tiếp tục dùng đường điều khiển đã nhận diện. **Chẩn đoán phần cứng** cho biết đường gửi màu hoặc lý do chưa có kênh LED RAM. Thông tin thanh RAM từ Windows dùng để hiển thị model và khe cắm.

Nhóm **Quạt và ARGB** liệt kê hub hoặc vùng LED mà bộ điều khiển báo là quạt, ARGB hay đầu ra digital LED. Quạt gắn qua đầu ARGB thụ động dùng kênh LED của mainboard hoặc hub. Điều khiển tốc độ quạt thuộc giao diện phần cứng khác. Bộ cài `GlowRelay-Setup.exe` tự tạo shortcut **GlowRelay** ngoài Desktop.

Chọn **Cài đặt → RAM qua Windows hoặc OpenRGB** để dùng RAM RGB độc lập với bộ G.SKILL. Nếu RAM xuất hiện trong Windows Dynamic Lighting, GlowRelay dùng LampArray. Với RAM dùng SMBus, chạy OpenRGB SDK protocol 6 trên localhost. OpenRGB trên Windows cần driver PawnIO và quyền truy cập phần cứng. [OpenRGB](https://openrgb.org/releases.html) · [PawnIO](https://pawnio.eu/)

ENE HAL vẫn là đường tương thích tùy chọn cho máy đã có runtime của hãng. GlowRelay tự quét lại khi runtime được đăng ký trong lúc ứng dụng đang mở.

Khi đã kiểm tra OpenRGB SDK, GlowRelay đối chiếu danh sách bộ điều khiển mỗi 5 giây và cập nhật khi danh sách đổi hoặc SDK kết nối lại. Lỗi đọc một bộ điều khiển có mã riêng trong **Chẩn đoán phần cứng → Sao chép chẩn đoán**. Trong **Sơ đồ LED → Hiệu chỉnh thiết bị**, có thể thử đỏ, xanh lá hoặc xanh dương trong 1,2 giây. Với OpenRGB, có thể chọn một vùng khi số địa chỉ của các vùng khớp với thiết bị.

## Kiến trúc và build

- `engine/` chứa renderer Rust, đồng hồ đơn điệu, bảng hiệu ứng, bộ hòa trộn, FFT và cầu nối WASAPI C++. `Effects.cs` kiểm tra và nạp DLL. `Lighting.cs` lập lịch với bộ định thời .NET, giới hạn một lượt ghi đang xử lý cho từng thiết bị. `ColorEngine.cs` xử lý chuyển tiếp và hiệu chỉnh đầu ra. `OpenRGB.cs` giao tiếp với SDK server. Việc chuyển toàn bộ scheduler, transition và calibration sang Rust vẫn còn mở.
- `ConsoleWindow.cs`, `Layout.cs`, `Controls.cs`, `Mapping.cs`, `Editor.cs` và `Theme.xaml` tạo giao diện WPF. `Session.cs` và `WindowsSession.cs` xử lý hồ sơ, khay và sự kiện hệ thống.
- Trên Windows x64, cần .NET Framework 4.8, Windows SDK 10.0.26100.0, bộ công cụ Rust target `x86_64-pc-windows-gnu` và MinGW-w64 có `g++` và `ar` trên PATH. Chạy `.\build.ps1` tại thư mục dự án. Để tạo MSI từ EXE vừa build, chạy `powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\package.ps1`.
- Mã ứng dụng dùng thư viện chuẩn Rust cùng các API Windows, .NET Framework, WPF và WASAPI. Engine không dùng crate bên ngoài. Không đóng gói mã nguồn OpenRGB, plugin OpenRGB, LibreHardwareMonitor hay driver bên thứ ba. OpenRGB/LibreHardwareMonitor là tích hợp tùy chọn do người dùng vận hành. Logo xuất phát từ PNG người dùng cung cấp. Bản hiện tại chưa ký Authenticode.

## Bằng chứng kiểm tra ngày 03/12/2026

| Phase | Kiểm tra | Kết quả |
|---|---|---|
| Nhận diện và giao diện | Mở file EXE, xem logo, mở hộp thoại thư viện bằng Windows UI Automation | Có cửa sổ đúng tên và đủ 17 lựa chọn. 216 trường hợp layout WPF qua kiểm tra với VI/EN, sáng/tối, độ dài danh sách và các chiều rộng logic theo DPI |
| Engine | 4 bài test Rust, gọi qua ABI từ bản EXE, kiểm tra dữ liệu 17 đường render | Đạt. FFT dùng tín hiệu thử và các hiệu ứng theo nguồn dùng đầu vào kiểm soát trong bài test |
| Hồ sơ | Nhân bản, xuất dữ liệu và mở lại một cửa sổ với cấu hình đã lưu | Khôi phục đúng hồ sơ, hiệu ứng tùy chỉnh, độ sáng |
| LampArray | Quét thật và chạy ứng dụng trên Windows | Thấy 1 địa chỉ. Lần chạy đầu bị từ chối. Khi mở lại từ khay, đường ghi LampArray hoàn tất và UI báo đang điều khiển. Chưa có quan sát quang học |
| OpenRGB | Kiểm tra với server thử nghiệm cục bộ, gồm nhận dạng, frame Direct, mode native, chống gửi lại mode và đổi kích thước vùng | Gói tin và xác nhận khớp. Chưa kiểm chứng trên server OpenRGB và thiết bị vật lý |
| Khay | Khởi chạy với `--tray`, mở bản thứ hai, kiểm tra PID và cửa sổ | Khởi chạy ẩn. Bản thứ hai kết thúc. Cửa sổ của tiến trình cũ xuất hiện sau khoảng 117 ms trong lượt đo |
| Bộ cài | Cài MSI theo người dùng vào đường dẫn thử, so SHA-256, kiểm tra Start Menu rồi gỡ bằng mã sản phẩm | Đạt sau khi sửa tìm đường dẫn khi gỡ. Tệp cài và shortcut thử đã được dọn |

Trong một lượt đo, working set khoảng **93,9 MiB ở khay** và **105,1 MiB khi mở cửa sổ**. Mục tiêu 30 MB/80 MB chưa đạt. Một lượt khởi chạy trước đó quan sát thấy cửa sổ sau khoảng 634 ms. Phép lấy mẫu CPU ngắn ở chế độ tĩnh chưa đủ để xác nhận mục tiêu hiệu suất dài hạn. Các số trên gắn với máy và phiên đo cụ thể.

Các mục còn cần thử thực tế gồm hiệu ứng động trên dải nhiều địa chỉ, pha giữa RAM/mainboard/fan, audio loopback và màn hình trong phiên thật, cảm biến CPU/GPU, Sleep/Hibernate/shutdown, khởi động sau đăng nhập, DPI khác nhau giữa hai màn hình và tác động đến FPS trò chơi. Chưa có dữ liệu xác nhận tương thích cho từng model. Các mục triển khai còn mở gồm thu RAM nền, thông báo hotplug chủ động từ backend OpenRGB và tự nhận biết chuẩn điện của đầu cắm.
