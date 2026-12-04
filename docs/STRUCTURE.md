# Cấu trúc GlowRelay

```text
led-custom/
├── src/
│   ├── app/          Điểm vào, hồ sơ, chạy nền, sự kiện Windows
│   ├── ui/           Cửa sổ WPF, bản đồ LED, trình chỉnh hiệu ứng
│   └── lighting/     Lập lịch khung màu, bộ nạp hiệu ứng, giao tiếp thiết bị
├── engine/           Mã nguồn Rust và cầu nối WASAPI C++
├── assets/           Logo PNG và biểu tượng ICO
├── build/native/     Tệp trung gian tạo khi build
├── tests/            Kiểm tra layout, release và OpenRGB SDK giả lập
├── docs/             Hướng dẫn, audit và sơ đồ này
├── preview/          Ảnh xem trước
├── legacy/           EXE và cấu hình MẠCH. cũ
├── .understand-anything/  Đồ thị kiến trúc
├── build.ps1         Biên dịch EXE
├── package.ps1       Đóng gói MSI từ EXE
├── GlowRelay.exe     Bản chạy dùng cho mục khởi động cùng Windows
└── GlowRelay.msi     Bản cài Windows
```

```mermaid
flowchart LR
    Program["Program / Session"] --> UI["ConsoleWindow / Lưu"]
    UI --> Lighting["Lighting / Lập lịch khung"]
    Lighting --> Renderer["Effects / Rust"]
    Lighting --> IT5711["IT5711 / main và ARGB"]
    Lighting --> ENE["ENE / RAM"]
    Lighting --> Windows["Windows LampArray"]
    Lighting --> SDK["OpenRGB SDK tùy chọn"]
```

Chạy các lệnh sau từ thư mục gốc.

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
powershell -NoProfile -STA -ExecutionPolicy Bypass -File tests/Verify-Release.ps1
powershell -NoProfile -STA -ExecutionPolicy Bypass -File tests/Verify-Layout.ps1
python tests/check_sdk.py
powershell -NoProfile -ExecutionPolicy Bypass -File package.ps1
```
