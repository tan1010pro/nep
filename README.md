# Nếp — bản dựng lại tại C:\prj\expense

Mở backend bằng Rider: `C:\prj\expense\backend\Expense.sln`. Startup project là `Expense.Api`.

## Trạng thái đã dựng lại

- Backend ASP.NET Core .NET 10 theo bốn project Domain, Application, Infrastructure và Api.
- SQLite local, EF Core migration, đăng ký/đăng nhập, JWT, refresh token, logout, sổ cá nhân riêng cho mỗi tài khoản.
- BAL-01: thiết lập số dư ban đầu một lần, nhận diện lần gửi lại bằng `operationId`.
- CAT-01: danh mục Thu/Chi riêng từng sổ, hai danh mục “Khác” mặc định, tạo danh mục và chống tạo trùng khi gửi lại.
- TX-01: ghi khoản Chi, kiểm tra danh mục thuộc sổ cá nhân, chống ghi trùng và tính số dư hiện tại từ mốc theo dõi.
- Expo mobile: đăng ký, đăng nhập, xem sổ, thiết lập số dư ban đầu, tạo danh mục Chi, ghi Thu/Chi, lọc lịch sử, sửa và xóa mềm giao dịch, xem số dư và đăng xuất. Access token chỉ ở bộ nhớ; mở lại app cần đăng nhập lại.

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

`GET /api/books/me` trả sổ của người đang đăng nhập. `GET /api/dashboard` trả số dư hiện tại, tổng Thu/Chi và các giao dịch gần đây.

Kiểm tra HTTP thực với API đang chạy: dùng Node 24 chạy `tests/auth-bal01-smoke.mjs` từ thư mục repo.

## API học buổi 5

Tất cả endpoint bên dưới yêu cầu `Authorization: Bearer <accessToken>` và chỉ truy cập sổ của chính người đăng nhập.

- `GET /api/books/me/categories`: danh mục còn hoạt động, có thể lọc `?kind=Expense` hoặc `?kind=Income`.
- `POST /api/books/me/categories`: tạo danh mục với `operationId`, `kind` và `name`. Tạo mới trả 201, gửi lại y nguyên trả 200, cùng mã nhưng dữ liệu khác trả 409.
- `GET /api/books/me/transactions` trả trang gồm `items`, `page`, `pageSize`, `hasMore`. Mặc định 20 dòng mỗi trang.
- `POST /api/books/me/transactions`: ghi khoản Chi với `operationId`, `categoryId` của danh mục Chi trong sổ, `amountVnd`, `occurredOn` (YYYY-MM-DD) và `note` tùy chọn. Chỉ ghi một lần cho mỗi `operationId`.
- `GET /api/dashboard`: `currentBalanceVnd = openingAmountVnd + Thu - Chi` tính từ `trackingStartOn`.

Ví dụ JSON ghi Chi:

```json
{
  "operationId": "ea826185-4a5d-4e21-8dbf-dd7c0f9ff24e",
  "categoryId": "2719775f-c742-414c-925d-ea6920099ff4",
  "amountVnd": 45000,
  "occurredOn": "2026-12-14",
  "note": "Bữa trưa"
}
```

Kiểm tra HTTP của buổi 5 bằng `tests/cat-tx01-smoke.mjs` khi API đang chạy.

## Giao dịch buổi 6 đến 8

- `POST /api/books/me/transactions/income` ghi Thu với danh mục Thu. Lịch sử hỗ trợ `from`, `to`, `kind`, `categoryId`, `page` và `pageSize`.
- `PUT /api/books/me/transactions/{id}` nhận `version`, `categoryId`, `amountVnd`, `occurredOn` và `note` tùy chọn. Loại Thu/Chi giữ nguyên. Thành công trả 200 cùng phiên bản mới.
- `DELETE /api/books/me/transactions/{id}?version=2` xóa mềm dòng đang ở phiên bản 2 và trả 204. Dùng phiên bản đã đọc của giao dịch.
- Dòng đã xóa hoặc ngoài sổ trả 404. Khi gặp `409 version_conflict`, tải lại để xem thay đổi trước khi thử lại.

Xem [hướng dẫn buổi 8](docs/Buoi_08_Nep_Sua_va_Xoa_mem_giao_dich.md) để chạy `tests/tx08-smoke.mjs` với SQLite riêng.
