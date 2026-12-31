# Cấu hình và dữ liệu nhạy cảm

| Tên | Nơi sử dụng | Giá trị ví dụ / cách cấp |
| --- | --- | --- |
| `ConnectionStrings__Default` | Backend | `Data Source=App_Data/expense.db`, đường dẫn local không phải mật khẩu |
| `Jwt__Issuer`, `Jwt__Audience` | Backend | `nep-local`, `nep-client`: định danh không bí mật |
| `Jwt__Key` | Backend | Secret ký token, tối thiểu 32 byte; local được tạo bởi `scripts/initialize-dev.ps1` |
| `OPENAI_API_KEY` | Chỉ backend | Secret do OpenAI cấp; cấu hình trong môi trường backend |
| `OPENAI_MODEL` | Chỉ backend | Tên model Responses API được tài khoản cho phép |
| `OPENAI_AUDIO_MODEL` | Chỉ backend | Model transcription; mặc định `gpt-transcribe` |
| `EXPO_PUBLIC_API_URL` | Mobile | URL API có thể truy cập; công khai trong bundle, không phải nơi lưu key |

Để thử OpenAI, cấp `OPENAI_API_KEY` và `OPENAI_MODEL` vào tiến trình khởi chạy backend; không dán key vào chat, source, file mẫu hoặc issue. Với PowerShell, có thể nhập key ẩn bằng `Read-Host -AsSecureString` rồi chuyển sang biến môi trường của phiên; sau đó chạy `scripts/start-dev.ps1` trong cùng terminal. Nếu thay biến sau khi API đã chạy, khởi động lại API. `appsettings.Development.local.json` là file local bị ignore; nó không được mã hóa và không thay thế secret manager cho production.

`mobile/.env.example` chỉ chứa URL emulator, không chứa thông tin đăng nhập. `.env` và `.env.*` bị ignore trừ `.env.example`. URL `10.0.2.2` dành cho Android Emulator; điện thoại cần URL mạng tương ứng. Cấu hình production phải dùng HTTPS, quản lý secret và database theo môi trường triển khai.

Nếu secret từng được commit hoặc lộ, thu hồi/rotate tại nhà cung cấp ngay và kiểm tra lịch sử, log, artifacts. Xóa file hoặc thêm `.gitignore` không làm key cũ mất hiệu lực và không xóa commit cũ.
