# Audit GlowRelay ngày 03/12/2026

Đã rà mã C#, WPF, phần kết xuất Rust/C++, giao tiếp Windows và thiết bị, script build, gói cài và bài kiểm tra. Luồng màu đi từ cửa sổ WPF qua `Lighting` và bộ kết xuất Rust đến bộ điều khiển của từng thiết bị.

| Phát hiện | Xử lý |
| --- | --- |
| Qua các lần sửa, ARGB chuyển từ lệnh màu theo vùng sang truyền theo từng điểm. Vùng I/O Cover cũng từng bị coi là một dải LED. | Khôi phục lệnh màu theo vùng cho cả main và ARGB. Dùng đúng các slot của Z890 AORUS PRO ICE. Đưa IT5711 ra khỏi chế độ truyền trực tiếp khi khởi tạo. |
| Quét lại sau lỗi có thể tạo hai phiên HID cho main và ARGB trên cùng chip. Sau khi máy thức dậy, app có thể tái sử dụng phiên cũ. | Dùng một phiên theo đường dẫn HID và kết nối lại sau resume. |
| Một lần gửi thành công tới RAM đủ để trạng thái chung báo đang điều khiển. | Chỉ báo gửi xong khi mọi thiết bị đã chọn đều có lượt gửi thành công. Có thể mở chẩn đoán từ khay hệ thống. |
| Thanh trượt và lựa chọn hiệu ứng dùng chung biến với cấu hình đang áp dụng. Quét, khóa máy hoặc lưu tùy chọn có thể áp dụng hay lưu bản nháp trước khi bấm **Lưu**. | Còn mở. Cần tách cấu hình đang chỉnh và cấu hình đã lưu. |
| Hiệu ứng nhiều điểm như Comet lấy một mẫu màu cho mỗi nhóm main/fan, trong khi mỗi thanh RAM có nhiều điểm. | Còn mở. Bài thử màu tĩnh loại ảnh hưởng vị trí và độ dài đuôi khỏi phép thử điều khiển. |

Đã gửi đỏ, xanh lá và xanh dương tới main và fan qua IT5711, sau đó trả về màu đã lưu. Kết quả ghi USB thành công và quét lại đủ thiết bị. Màu phát ra và dây tín hiệu giữa hub quạt với main chưa được xác nhận trực tiếp. GIGABYTE liệt kê bản sửa tương thích ARGB trong gói firmware IT5711 dành cho bo này. Phiên audit chỉ thay mã GlowRelay. [Sơ đồ vùng OpenRGB](https://gitlab.com/CalcProgrammer1/OpenRGB/-/raw/master/Controllers/GigabyteRGBFusion2USBController/GigabyteFusion2USB_Devices.cpp) · [Trang hỗ trợ GIGABYTE](https://www.aorus.com/eu/motherboards/Z890-AORUS-PRO-ICE/support/driver)

Kiểm tra hồi quy qua nút **Lưu** trên máy thật. Gửi đỏ tĩnh tới main và fan khi loại RAM khỏi lần ghi, sau đó gửi xanh lá tĩnh đồng thời tới cả bốn thiết bị. Các lượt ghi thành công trong cả hai cấu hình, nên chưa thấy lỗi tranh chấp giữa ENE và IT5711 ở lớp giao tiếp. Bài kiểm tra dùng bản sao cấu hình, sau đó trả về màu và hiệu ứng đã lưu.

## RAM RGB ngày 04/12/2026

Windows nhận hai DIMM G.SKILL `F5-6400J3239G16G`. Trước khi sửa, Windows chưa đăng ký ENE HAL và không có OpenRGB SDK đang lắng nghe. Sau khi cài G.SKILL Trident Z Lighting Control 1.00.38 từ tệp ZIP có SHA-256 khớp manifest WinGet và EXE có chữ ký G.SKILL hợp lệ, GlowRelay nhận hai thiết bị ENE, mỗi thiết bị có 8 địa chỉ LED. [Manifest WinGet](https://github.com/microsoft/winget-pkgs/blob/master/manifests/g/GSKILL/TridentZLightingControl/1.00.38/GSKILL.TridentZLightingControl.installer.yaml)

Đường ghi ENE trả thành công trên cả hai DIMM cho ba màu đỏ, xanh lá và xanh dương ở mức 50%. Sau bài thử, ứng dụng gửi lại màu của hồ sơ hiện tại. Kết quả xác nhận việc gửi dữ liệu tới phần cứng. Màu phát ra chưa được quan sát trực tiếp. Bộ cài G.SKILL yêu cầu khởi động lại, dù bài thử ghi đã đạt trước khi khởi động lại. GlowRelay 1.4.1 tự quét lại khi phát hiện runtime ENE mới đăng ký.

### Kiểm tra đường RAM độc lập G.SKILL

OpenRGB portable 1.1 và PawnIO 2.2 nhận cả hai DIMM qua SMBus, mỗi thanh có 8 địa chỉ LED. Đã tắt đường ENE HAL trong GlowRelay 1.4.2 và xác nhận SDK OpenRGB nhận thành công lệnh đỏ, xanh lá và xanh dương ở mức 50% cho cả hai thanh. OpenRGB chỉ nghe trên `127.0.0.1:6742` và cấu hình thử chỉ bật bộ dò RAM ENE. Kết quả xác nhận các lượt ghi được SDK chấp nhận. Màu thực tế cần quan sát trên máy. [Bản phát hành OpenRGB](https://openrgb.org/releases.html) · [PawnIO](https://pawnio.eu/)
