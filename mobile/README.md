# Nếp mobile

Mở `C:\prj\expense\backend\Expense.sln` trong Rider và chạy API trước. Mobile dùng Expo SDK 58, cần Node 22.13+ hoặc 24.3+.

Từ `C:\prj\expense` trên Windows PowerShell, chạy script dùng Node 24 có sẵn trên máy và URL API cho Android Emulator:

```powershell
.\scripts\start-mobile.ps1
```

Trên máy này `node` toàn hệ thống là v18 và không phù hợp; script tự chọn Node 24 của Codex runtime. Với điện thoại thật, chạy script với `-ApiUrl 'https://dia-chi-api'` mà điện thoại truy cập được.

Kiểm TypeScript bằng `npm run typecheck`; kiểm lint bằng `npx expo lint` khi terminal đã dùng Node 24. App chưa lưu token qua lần khởi động lại. Sau khi bấm Lưu số dư ban đầu mà mất kết nối, giữ nguyên số tiền/ngày và thử lại cùng lần lưu.
