# Tình trạng dựng lại Nếp — 14/12/2026

Repo cũ ở `Documents/Codex/2026-10-26/ch-n-qu-t-ko-dc` đã bị xóa. Khi kiểm tra, chỉ còn `backend/.ai` và `backend/.idea`; không thấy `Expense.sln`, nguồn Nếp trong Thùng rác, bản zip hoặc Git remote của repo đó. Bản này được dựng lại ở `C:\prj\expense` theo ngữ cảnh chat và code BAL-01 đã đọc trước khi mất repo. Git history mới bắt đầu từ bản dựng lại.

## Có và đã kiểm

- Backend `.NET 10` build với 0 lỗi, 0 cảnh báo.
- Migration mới `InitialAccountsAndOpeningBalance` áp lên SQLite mới.
- HTTP thật: health, đăng ký, token bảo vệ dashboard, hai tài khoản có hai sổ riêng, BAL-01 lưu, gửi lại, xung đột và 0đ.
- Buổi 5: danh mục Thu/Chi mặc định và danh mục tự tạo, ghi khoản Chi, phân quyền theo sổ, kiểm tra mã thao tác để tránh ghi trùng, tính số dư hiện tại. Migration áp lên DB phát triển và API smoke CAT-01/TX-01 đã qua.
- Expo mobile TypeScript, lint và Android JavaScript bundle qua. Chưa chạy trên thiết bị hoặc tạo APK.

## Còn thiếu so với repo cũ

- DB local cũ và tài khoản trong đó; không có cách suy ra mật khẩu hay dữ liệu từ bản bàn giao.
- Angular web cũ và các mockup, SRS, fixture gốc. Tài liệu SRS v0.2 trước đây được lưu trên Drive: https://drive.google.com/drive/folders/157Wdii8hnDk9YUKM6HL-WFaqxnSVAvck
- UI mobile cũ không khôi phục nguyên byte; giao diện hiện tại được dựng lại để chạy luồng auth và BAL-01.
- Chưa có giao dịch Thu, sửa/xóa danh mục hoặc giao dịch, BAL-02, BAL-03, Android APK hoặc deploy.

Phần CAT-01 và TX-01 của buổi 5 đã được viết trực tiếp theo yêu cầu mới nhất của người dùng. Buổi sau giải thích từng đoạn từ request tới controller, service, repository, DB.
