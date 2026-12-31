# Kiến trúc backend Nếp

Mục tiêu là hướng phụ thuộc vào nghiệp vụ: Domain không tham chiếu Infrastructure; Application khai báo interface và use case; Infrastructure hiện thực truy cập dữ liệu hoặc nhà cung cấp; API chuyển HTTP vào application. Program.cs là composition root: nó biết implementation để đăng ký DI và chạy migration development.

## Dashboard

`GET /api/dashboard` → `DashboardController` đọc user ID từ token → `DashboardService` → `IDashboardRepository` → `DashboardRepository` dùng `ExpenseDbContext` → SQLite. Repository loại giao dịch xóa mềm và tính số dư từ mốc theo dõi; controller chuyển kết quả về response giữ tương thích với mobile.

## Auth

`GET /api/auth/me` → `AuthController` → `AuthService` → `IAuthRepository` → `AuthRepository`. Kiểm tra phiên khi xác thực token cũng đi qua `AuthService` và repository, không truy cập DbContext trực tiếp trong controller hay sự kiện JWT. Cookie và HTTP vẫn là trách nhiệm của API.

## Nhập nhanh

`QuickDraftController` nhận text/form file, kiểm tra định dạng HTTP và giới hạn kích thước → `QuickDraftService` kiểm tra nghiệp vụ đầu vào và điều phối → `IQuickDraftAi` → `OpenAiQuickDraft` gọi OpenAI. AI trả bản nháp, không ghi DB. Khi người dùng xác nhận, app gọi API giao dịch hiện có: controller → service → repository → SQLite, áp quyền và `OperationId` như bình thường.

## Hướng dẫn đọc và giới hạn

Đọc interface trong `Expense.Application` trước, rồi service, controller và implementation trong `Expense.Infrastructure`. Interface mô tả khả năng cần có; không cần tạo interface cho từng class chỉ để tăng số lượng file. Dự án vẫn còn code tập trung tại Program.cs, domain entities đi qua một số application contracts, và nhiều truy vấn/phần xử lý cần tiếp tục đánh giá; không coi refactor này là chứng nhận toàn bộ dự án đã hoàn toàn Clean Architecture. Chưa có kiểm thử tự động đủ rộng cho mọi lỗi AI, tải lớn và nhiều phiên đồng thời.
