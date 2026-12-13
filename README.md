# Nếp — bản dựng lại tại C:\prj\expense

Mở backend bằng Rider: `C:\prj\expense\backend\Expense.sln`. Startup project là `Expense.Api`.

## Trạng thái đã dựng lại

- Backend ASP.NET Core .NET 10 theo bốn project Domain, Application, Infrastructure và Api.
- SQLite local, EF Core migration, đăng ký/đăng nhập, JWT, refresh token, logout, sổ cá nhân riêng cho mỗi tài khoản.
- BAL-01: thiết lập số dư ban đầu một lần, nhận diện lần gửi lại bằng `operationId`.
- Expo mobile: đăng ký, đăng nhập, xem sổ, thiết lập số dư ban đầu và đăng xuất. Access token chỉ ở bộ nhớ; mở lại app cần đăng nhập lại.

Đây là bản dựng lại từ ngữ cảnh bàn giao và code đã kiểm chứng trong chat. DB cũ, Angular web, bộ SRS và lịch sử Git cũ không nằm trong bản này. Xem `docs/REBUILD_STATUS.md`.

## Chạy API trên Windows PowerShell

SDK .NET 10.0.403 đã được cài riêng tại `work/tooling/dotnet/`. Từ `C:\prj\expense`:

```powershell
.\scripts\start-dev.ps1
```

API: http://127.0.0.1:5088/api/health. Lần chạy đầu tạo cấu hình JWT local và áp migration vào `backend/Expense.Api/App_Data/expense.db`. Dừng bằng `Ctrl+C`. Kiểm build:

Swagger UI (chỉ trong môi trường Development): http://127.0.0.1:5088/swagger. Để thử endpoint cần đăng nhập, gọi `POST /api/auth/register` hoặc `POST /api/auth/login`, sao chép `accessToken`, bấm **Authorize** rồi dán token (không thêm chữ `Bearer`).

```powershell
.\scripts\check-dev.ps1
```

## Chạy mobile

Xem [hướng dẫn mobile](mobile/README.md). Cần Node 22.13+ hoặc 24.3+; máy này có Node 24 trong Codex runtime. URL Android Emulator là `http://10.0.2.2:5088`.

## API học buổi 4

`POST /api/auth/register` nhận `email`, `password` (12–128 ký tự), `displayName`. Response chứa `accessToken`. Khi đăng ký, backend tạo `User` và `Book` có `OwnerId = User.Id`.

`PUT /api/books/me/opening-balance` yêu cầu `Authorization: Bearer <accessToken>` và JSON:

```json
{
  "operationId": "a91efdbb-a29a-45d4-98a1-c2c479bf0388",
  "openingAmountVnd": 350000,
  "trackingStartOn": "2026-12-09"
}
```

`GET /api/books/me` trả sổ của người đang đăng nhập. `GET /api/dashboard` hiện còn trả số liệu Thu/Chi bằng 0; giao dịch chưa được triển khai.

Kiểm tra HTTP thực với API đang chạy: dùng Node 24 chạy `tests/auth-bal01-smoke.mjs` từ thư mục repo.
