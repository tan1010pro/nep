# Tình trạng dựng lại Nếp — 20/12/2026

## Cập nhật sau phản hồi kiến trúc

- Dashboard và hồ sơ đăng nhập đã đi qua Application service/interface và repository; Quick Draft gọi OpenAI qua interface và implementation ở Infrastructure. API response được giữ theo hợp đồng cũ. JWT session validation đi qua AuthService/IAuthRepository; Program.cs vẫn là composition root và áp migration development.
- Thêm `mobile/.env.example`, quy tắc ignore cấu hình local và tài liệu onboarding, cấu hình, kiến trúc. `appsettings.json` trong repo hiện chỉ có cấu hình local không bí mật; JWT key local do script tạo trong file bị ignore. Cần thu hồi key từng lộ nếu có, vì xóa file không xóa lịch sử.
- Đã thử build backend và các bài HTTP với SQLite riêng cho auth, dashboard, sửa/xóa, số dư, sổ gia đình, profile, nháp chữ khi thiếu key và session bị thu hồi. Chưa gọi OpenAI thật, chưa thử audio/camera trên thiết bị hay deployment. Refactor chưa biến toàn bộ hệ thống thành Clean Architecture hoàn chỉnh; xem `docs/ARCHITECTURE.md`.

Repo cũ ở `Documents/Codex/2026-10-26/ch-n-qu-t-ko-dc` đã bị xóa. Khi kiểm tra, chỉ còn `backend/.ai` và `backend/.idea`; không thấy `Expense.sln`, nguồn Nếp trong Thùng rác, bản zip hoặc Git remote của repo đó. Bản này được dựng lại ở `C:\prj\expense` theo ngữ cảnh chat và code BAL-01 đã đọc trước khi mất repo. Git history mới bắt đầu từ bản dựng lại.

## Có và đã kiểm

- Backend `.NET 10` build với 0 lỗi, 0 cảnh báo.
- Migration mới `InitialAccountsAndOpeningBalance` áp lên SQLite mới.
- HTTP thật: health, đăng ký, token bảo vệ dashboard, hai tài khoản có hai sổ riêng, BAL-01 lưu, gửi lại, xung đột và 0đ.
- Buổi 5: danh mục Thu/Chi mặc định và danh mục tự tạo, ghi khoản Chi, phân quyền theo sổ, kiểm tra mã thao tác để tránh ghi trùng, tính số dư hiện tại. Migration áp lên DB phát triển và API smoke CAT-01/TX-01 đã qua.
- Expo mobile TypeScript, lint và Android JavaScript bundle qua. Chưa chạy trên thiết bị hoặc tạo APK.
- Buổi 6: ghi Thu, gửi lại không ghi trùng và cập nhật số dư; code đã có trong backend/mobile.
- Buổi 7: lịch sử lọc theo ngày, loại, danh mục và phân trang; build .NET, TypeScript, lint, Android bundle và bài thử HTTP với hai tài khoản đã qua.
- Buổi 8: sửa và xóa mềm Thu/Chi trong sổ cá nhân. PUT và DELETE kiểm phiên bản ngay trong câu lệnh UPDATE. Đã qua build .NET, TypeScript, lint, bundle Android và HTTP với SQLite thử riêng. Đã kiểm phân quyền hai tài khoản, hai PUT đồng thời, số dư qua mốc theo dõi, lịch sử và dòng xóa mềm trong DB. Xem [tài liệu buổi 8](Buoi_08_Nep_Sua_va_Xoa_mem_giao_dich.md) và `tests/tx08-smoke.mjs`.
- Buổi 9: đổi tên, lưu trữ danh mục và chỉnh số dư ban đầu cùng ngày bắt đầu theo dõi. Đã kiểm API với SQLite riêng, hai tài khoản, dữ liệu lịch sử, xung đột và số dư. Repo dựng lại chưa có đặc tả BAL-02/BAL-03 nên quy tắc chỉnh mốc hiện tại là đề xuất cần đối chiếu nghiệp vụ gốc. Chưa có khôi phục danh mục và giao diện tạo danh mục Thu, nên không nên lưu trữ danh mục Thu cuối cùng.
- Buổi 10: sổ gia đình, quyền Owner/Editor/Viewer và giao dịch Thu/Chi riêng. Đã kiểm build, TypeScript, lint, bundle Android, API bốn tài khoản và migration trên bản sao SQLite buổi 9. Chưa kiểm trên thiết bị. Bản học cho chủ sổ thêm tài khoản trực tiếp, chưa có lời mời/chấp nhận, thay đổi hoặc thu hồi quyền, danh mục hay dashboard gia đình; tối đa 50 giao dịch gần đây.

## Còn thiếu so với repo cũ

- DB local cũ và tài khoản trong đó; không có cách suy ra mật khẩu hay dữ liệu từ bản bàn giao.
- Angular web cũ và các mockup, SRS, fixture gốc. Tài liệu SRS v0.2 trước đây được lưu trên Drive: https://drive.google.com/drive/folders/157Wdii8hnDk9YUKM6HL-WFaqxnSVAvck
- UI mobile cũ không khôi phục nguyên byte; giao diện hiện tại được dựng lại để chạy luồng auth và BAL-01.
- Chưa đối chiếu được đặc tả gốc BAL-02/BAL-03. Chưa có Android APK hoặc deploy. Chưa kiểm trên thiết bị thật.

Phần CAT-01 và TX-01 của buổi 5 đã được viết trực tiếp theo yêu cầu mới nhất của người dùng. Buổi sau giải thích từng đoạn từ request tới controller, service, repository, DB.
