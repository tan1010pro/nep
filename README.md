# Nếp quản lý thu chi

Nếp là ứng dụng học và thực hành quản lý thu chi: backend ASP.NET Core, SQLite và ứng dụng Expo/React Native. Người dùng có sổ cá nhân, giao dịch Thu/Chi, lịch sử, báo cáo tháng, sổ gia đình và tính năng AI tạo gợi ý hoặc bản nháp. Đây là bản dựng lại, chưa phải sản phẩm đã triển khai; các giới hạn và phần chưa kiểm chứng được ghi tại [REBUILD_STATUS](docs/REBUILD_STATUS.md).

## Bắt đầu cho người mới

Chuẩn bị .NET SDK 10, Node.js đáp ứng Expo SDK 58 (22.13+ hoặc 24.3+), npm và Android Emulator hoặc điện thoại. Mở `backend/Expense.sln` bằng Rider hoặc VS Code. Lệnh dưới đây chạy tại thư mục gốc repo trong PowerShell trên Windows; thay đường dẫn theo vị trí bạn clone.

```powershell
cd C:\prj\expense
.\scripts\start-dev.ps1
```

Lần đầu script tạo `backend/Expense.Api/appsettings.Development.local.json` chứa JWT key ngẫu nhiên và chỉ dùng local. File này và `backend/Expense.Api/App_Data/` bị Git bỏ qua. Backend development tự áp EF Core migrations; dữ liệu local nằm trong SQLite. Kiểm tra `http://127.0.0.1:5088/api/health`, Swagger tại `http://127.0.0.1:5088/swagger`. Dừng bằng Ctrl+C. Không dùng key local hoặc cấu hình này cho production.

Mở terminal khác:

```powershell
cd C:\prj\expense\mobile
npm ci
Copy-Item .env.example .env
npx expo start
```

`.env.example` mặc định dùng `http://10.0.2.2:5088` cho Android Emulator. Điện thoại thật cần địa chỉ backend có thể truy cập từ điện thoại, cùng cấu hình mạng phù hợp; localhost trên điện thoại không phải máy tính. Đọc [mobile/README.md](mobile/README.md) và [Expo environment variables](https://docs.expo.dev/guides/environment-variables/). Không đưa secret vào biến `EXPO_PUBLIC_`: Expo đưa các giá trị này vào app.

## Cấu hình và secret

`appsettings.json` chỉ có cấu hình mặc định không bí mật: đường dẫn SQLite cục bộ, JWT issuer/audience và logging; không có JWT signing key hay OpenAI key. Xem [hướng dẫn cấu hình](docs/CONFIGURATION.md) để thiết lập `Jwt__Key`, `OPENAI_API_KEY`, `OPENAI_MODEL` và model âm thanh. Key thực không được ghi vào source, `.env.example` hay Git; `.env` và file settings local đã bị ignore. Một key đã từng commit hoặc lộ ra cần được thu hồi/thay thế ở nhà cung cấp: xóa khỏi file hiện tại không xóa lịch sử Git.

## Kiến trúc

```text
Mobile → API Controller → Application Service → interface
                                                  ↓
                             Infrastructure repository / OpenAI client
                                                  ↓
                                             SQLite / OpenAI
```

`Domain` chứa entity và quy tắc nền; `Application` chứa use case, contract và interface; `Infrastructure` hiện thực truy cập SQLite và OpenAI; `Api` nhận HTTP, xác thực và chuyển kết quả. `Program.cs` là composition root cấu hình DI, JWT và migration development. Xem [kiến trúc và giới hạn](docs/ARCHITECTURE.md).

## Các API chính

| Nhóm | Endpoint | Mục đích |
| --- | --- | --- |
| Auth | `POST /api/auth/register`, `/login`; `GET /api/auth/me` | Tài khoản và phiên đăng nhập |
| Sổ | `GET /api/books/me`, `PUT /api/books/me/opening-balance` | Sổ cá nhân và số dư đầu kỳ |
| Giao dịch | `GET/POST /api/books/me/transactions`, `POST .../income`, `PUT/DELETE .../{id}` | Thu/Chi, lọc, sửa, xóa mềm |
| Dashboard | `GET /api/dashboard` | Số dư và giao dịch gần đây |
| Báo cáo | `GET /api/books/me/reports/monthly?year=2026&month=12` | Tổng Thu/Chi trong tháng |
| Gợi ý | `POST /api/books/me/reports/monthly/advice?year=2026&month=12` | Gợi ý dựa trên số tổng hợp |
| Nhập nhanh | `POST /api/books/me/quick-draft/text`, `/audio`, `/receipt` | Tạo bản nháp, người dùng xác nhận trước khi lưu |
| Gia đình | `/api/family-books` | Tạo sổ, thành viên và giao dịch gia đình |

Endpoint bảo vệ cần `Authorization: Bearer <accessToken>`. `operationId` giúp nhận diện yêu cầu tạo được gửi lại; sửa/xóa giao dịch dùng `version` để phát hiện xung đột. AI có thể sai: app không tự lưu bản nháp, và dữ liệu gửi đi được thông báo trên giao diện.

## Kiểm tra trước khi gửi thay đổi

```powershell
cd C:\prj\expense
.\scripts\check-dev.ps1
cd mobile
npm run typecheck
npm run lint
npx expo export --platform android --output-dir dist
```

Bundle JavaScript không phải APK đã cài. Các bài HTTP trong `tests/` tạo tài khoản và dữ liệu: chỉ chạy với API dùng **SQLite thử riêng**, không chạy vào database cá nhân. Ví dụ `NEP_API_URL=http://127.0.0.1:<port-thu>` và xem từng script trước khi chạy. Chưa có kiểm thử đầy đủ trên thiết bị hoặc OpenAI thật; không công bố là đã qua nếu chưa thực hiện.

## Hỗ trợ và giới hạn

`Jwt:Key` thiếu: chạy script khởi tạo local hoặc cấp `Jwt__Key` an toàn. Mobile không kết nối: kiểm tra API đang chạy, địa chỉ emulator/điện thoại và mạng. AI báo chưa cấu hình: kiểm tra biến môi trường trên **tiến trình backend**, quyền model và thanh toán API; không gửi key trong issue. Xem [REBUILD_STATUS](docs/REBUILD_STATUS.md) về dữ liệu cũ, quyền sổ gia đình, triển khai và những phần chưa hoàn tất.
