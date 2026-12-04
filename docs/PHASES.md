# MẠCH. — Kế hoạch triển khai Adaptive UI

| Phase | Task | Phép kiểm tra trước khi chuyển bước | Trạng thái |
|---|---|---|---|
| 1. Baseline | Build lại mã hiện có và chạy bộ kiểm tra bố cục | Build x64 và 108 trường hợp WPF | Đạt · build và 108/108 |
| 2. Truy cập điều khiển | Bổ sung lối tới bảng điều khiển từ thanh cố định trong bố cục một cột | Danh sách dài, chuyển rộng/hẹp, cuộn tới tiêu đề nhóm, nút trong viewport | Đạt · 108/108, đã kiểm tra vị trí sau khi bấm |
| 3. Khôi phục cửa sổ | Lưu DPI cùng kích thước, quy đổi theo màn hình đích, đọc lại cấu hình cũ | DPI tăng/giảm, màn hình tọa độ âm, vùng làm việc nhỏ, cấu hình cũ | Đạt · 6 mức DPI hai chiều và cấu hình cũ |
| 4. Hồi quy | Kiểm tra lại bản build cuối sau các thay đổi | Ma trận VI/EN, sáng/tối, danh sách 0/1/40, tính ổn định của engine khi đổi UI | Đạt · 216/216, engine, timer và đồng hồ hiệu ứng giữ nguyên |

Kiểm tra WPF trong bộ nhớ sử dụng chiều rộng logic. Việc kéo cửa sổ thật qua hai màn hình khác DPI khi LED đang chạy cần bằng chứng riêng.





## Nâng cấp GlowRelay · 03/12/2026

Các phase tiếp theo đã triển khai gồm nhận diện GlowRelay và song ngữ, engine hiệu ứng và preview, phần cứng và mapping, hồ sơ và khay, kiểm tra Release và cài/gỡ MSI. Bằng chứng và các hạng mục còn mở được ghi theo từng phase trong [báo cáo GlowRelay](GLOWRELAY.md).
