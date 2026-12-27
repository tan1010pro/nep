# Nếp mobile

Mở `C:\prj\expense\backend\Expense.sln` trong Rider và chạy API trước. Mobile dùng Expo SDK 58, cần Node 22.13+ hoặc 24.3+.

Từ `C:\prj\expense` trên Windows PowerShell, chạy script dùng Node 24 có sẵn trên máy và URL API cho Android Emulator:

```powershell
.\scripts\start-mobile.ps1
```

Trên máy này `node` toàn hệ thống là v18 và không phù hợp; script tự chọn Node 24 của Codex runtime. Với điện thoại thật, chạy script với `-ApiUrl 'https://dia-chi-api'` mà điện thoại truy cập được.

Sau khi đăng ký, app có hai danh mục mặc định “Khác” cho Thu và Chi. Bạn có thể thêm danh mục Chi, ghi Thu/Chi và lọc lịch sử theo ngày, loại hoặc danh mục. Mỗi trang có tối đa 20 giao dịch.

Trong **Lịch sử giao dịch**, bấm **Sửa** để thay số tiền, ngày, ghi chú hoặc danh mục cùng loại. Bấm **Xóa** rồi xác nhận để xóa mềm. Sau khi ghi, app tải lại số dư và trang đầu theo bộ lọc đã áp dụng. Khi gặp xung đột phiên bản hoặc mất kết nối, kiểm tra lịch sử và số dư trước khi thử lại.

Kiểm TypeScript bằng `npm run typecheck`; kiểm lint bằng `npx expo lint` khi terminal đã dùng Node 24. App chưa lưu token qua lần khởi động lại. Nếu mất kết nối sau khi lưu số dư, tạo danh mục hoặc ghi Chi, giữ nguyên dữ liệu và bấm lại; app gửi lại cùng mã thao tác để API không tạo bản ghi trùng.
