# Nếp: lộ trình 14 buổi

Trạng thái ngày 17/12/2026: buổi 1–5 đã dựng lại trong repo; buổi 6 có tài liệu và code mẫu để tự dán, chưa được áp vào code chính. Buổi 7–14 là kế hoạch, cần kiểm lại với repo ở đầu mỗi buổi.

| Buổi | Nội dung | Dấu hiệu hoàn thành |
| --- | --- | --- |
| 1–5 | Auth, sổ cá nhân, số dư ban đầu, danh mục Thu/Chi, ghi Chi | Các luồng đã có trong bản dựng lại. |
| 6 | Ghi Thu và kiểm số dư | Thu tăng số dư; gửi lại không ghi hai lần. |
| 7 | Lịch sử và bộ lọc | Lọc theo ngày, loại, danh mục; phân trang trên mobile. |
| 8 | Sửa và xóa mềm giao dịch | Số dư tính lại đúng, có kiểm tra ghi đồng thời. |
| 9 | Sửa/lưu trữ danh mục và chỉnh mốc số dư | Giữ đúng ràng buộc dữ liệu cũ, BAL-02/BAL-03. |
| 10 | Sổ gia đình và quyền cơ bản | Tạo sổ, thêm thành viên, giới hạn quyền xem và ghi. |
| 11 | Báo cáo và gợi ý AI | Tổng Thu/Chi theo tháng; AI đưa gợi ý dựa trên số liệu đã tổng hợp. |
| 12 | Nhập nhanh bằng AI | Câu tự nhiên thành bản nháp Thu/Chi; người dùng xác nhận mới lưu. |
| 13 | Kiểm thử và đóng gói Android | Luồng chính qua kiểm thử; có bản build cài được. |
| 14 | Triển khai và kiểm tra đầu cuối | API triển khai, Android kết nối và chạy kịch bản thật. |

## Phạm vi AI của MVP

- **Gợi ý:** AI nhận số liệu Thu/Chi đã tổng hợp để nhận xét xu hướng và gợi ý. Cần tách rõ dữ liệu thực tế khỏi lời gợi ý của AI.
- **Nhập nhanh:** ví dụ người dùng viết “ăn trưa 45.000 hôm nay”. AI trả bản nháp gồm loại giao dịch, số tiền, ngày, danh mục và ghi chú. Người dùng được sửa và phải bấm Lưu. Sau đó app gọi API Thu/Chi hiện có; backend vẫn kiểm quyền trên sổ, danh mục, dữ liệu và `OperationId`.
- Claude trong Rider là công cụ giúp viết code. Nó không tự tạo chức năng AI trong ứng dụng Nếp. Repo hiện chưa có code AI. Nhà cung cấp model và cách vận hành sẽ được chọn khi bắt đầu buổi 11; khóa truy cập phải nằm ở backend, không đặt trong mobile.

Để giữ 14 buổi, phần sổ gia đình và quyền cơ bản được gộp vào buổi 10. Nếu khối lượng thực tế lớn hơn dự kiến, cần cắt bớt phạm vi từng buổi thay vì âm thầm bỏ hai tính năng AI.
