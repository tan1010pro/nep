# Nếp mobile

Mở `C:\prj\expense\backend\Expense.sln` trong Rider và chạy API trước. Mobile dùng Expo SDK 58, cần Node 22.13+ hoặc 24.3+.

Từ `C:\prj\expense` trên Windows PowerShell, chạy script dùng Node 24 có sẵn trên máy và URL API cho Android Emulator:

```powershell
.\scripts\start-mobile.ps1
```

Trên máy này `node` toàn hệ thống là v18 và không phù hợp; script tự chọn Node 24 của Codex runtime. Với điện thoại thật, chạy script với `-ApiUrl 'https://dia-chi-api'` mà điện thoại truy cập được.

Sau khi đăng ký, app có hai danh mục mặc định “Khác” cho Thu và Chi. Chọn một danh mục Chi, nhập số tiền/ngày/ghi chú rồi lưu khoản Chi. Màn hình hiển thị số dư hiện tại và 20 khoản Chi gần đây. Có thể thêm danh mục Chi ngay trên màn hình này; API cũng hỗ trợ danh mục Thu, còn giao diện tạo Thu sẽ làm ở buổi sau.

Kiểm TypeScript bằng `npm run typecheck`; kiểm lint bằng `npx expo lint` khi terminal đã dùng Node 24. App chưa lưu token qua lần khởi động lại. Nếu mất kết nối sau khi lưu số dư, tạo danh mục hoặc ghi Chi, giữ nguyên dữ liệu và bấm lại; app gửi lại cùng mã thao tác để API không tạo bản ghi trùng.
