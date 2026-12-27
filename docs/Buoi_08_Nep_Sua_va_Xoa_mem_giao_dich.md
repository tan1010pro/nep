# Nếp buổi 8   Sửa và xóa mềm giao dịch thu chi

Bạn đã ghi Chi 45.000đ nhưng hóa đơn là 60.000đ. Mở **Lịch sử giao dịch**, chọn **Sửa**, nhập 60000 rồi bấm **Lưu thay đổi**. Nếu sổ có 1.000.000đ ban đầu và một khoản Thu 200.000đ, số dư giảm từ **1.155.000đ** xuống **1.140.000đ**. Sổ vẫn có hai giao dịch.

Buổi này nối thao tác đó với câu lệnh ghi ở SQLite. Mở `C:\prj\expense\backend\Expense.sln` trong Rider. Các đoạn trích dưới đây lấy từ mã buổi 8. Dùng tên hàm để tìm trong repo khi đặt breakpoint.

## 1 Gửi một yêu cầu cụ thể

Đăng nhập, gọi `GET /api/books/me/transactions` và chọn dòng Chi trong `items`. Lấy `id`, `categoryId` và `version` của chính dòng đó. Ví dụ dùng ngày 18/12/2026 làm mốc theo dõi. Thay hai GUID minh họa bằng ID thực của bạn.

```http
PUT /api/books/me/transactions/119e43b6-9470-4c2d-a9bd-821937bc7fe4
Authorization: Bearer <accessToken>
Content-Type: application/json

{
  "version": 1,
  "categoryId": "b1f34201-c2c4-42de-b263-3143d10d0ed0",
  "amountVnd": 60000,
  "occurredOn": "2026-12-18",
  "note": "Phở"
}
```

Khi thành công, API trả **200** với cùng `id`, số tiền 60000 và `version` bằng 2. PUT gửi đủ các trường có thể sửa. Bỏ ghi chú sẽ xóa nội dung ghi chú. Loại Thu hoặc Chi được giữ nguyên.

## 2 Theo dấu yêu cầu

1. Mobile giữ phiên bản khi mở form. Controller lấy người dùng từ token và ID giao dịch từ đường dẫn.
2. Service tìm sổ cá nhân, đọc giao dịch còn hiệu lực, kiểm phiên bản, dữ liệu và danh mục.
3. Repository yêu cầu SQLite chỉ sửa dòng còn khớp phiên bản. SQLite trả số dòng đã ghi.
4. Controller trả kết quả. Mobile tải lại dashboard và trang đầu theo bộ lọc đang dùng.

Muốn xóa khoản vừa sửa, gửi `DELETE /api/books/me/transactions/{id}?version=2` với cùng token. Thay `{id}` bằng GUID giao dịch. Phản hồi **204** có phần thân rỗng. Số dư lúc này là **1.200.000đ**.

## 3 Controller nhận dữ liệu từ đâu

Mở `backend/Expense.Api/Controllers/TransactionsController.cs`. Thuộc tính `[Authorize]` áp dụng cho cả lớp. `Program.cs` kiểm token và phiên đăng nhập trước khi action chạy. Chuỗi `sub` chứa ID người dùng đã xác thực.

```csharp
[HttpPut("{id:guid}")]
public async Task<IActionResult> Update(
    Guid id, UpdateTransactionInput input, CancellationToken ct)
{
    var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
    var row = await transactions.UpdateAsync(ownerId, id, input, ct);
    return Ok(View(row, false));
}

[HttpDelete("{id:guid}")]
public async Task<IActionResult> Delete(
    Guid id, [FromQuery] long? version, CancellationToken ct)
{
    var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
    await transactions.DeleteAsync(ownerId, id, version, ct);
    return NoContent();
}
```

Trong C, bạn có thể tự tách đường dẫn, đọc JSON rồi đưa các trường vào một struct. ASP.NET Core làm bước ánh xạ này. `{id:guid}` lấy ID từ URL, `[FromQuery]` đọc phần sau dấu hỏi. Với PUT, framework đọc JSON vào record dưới đây.

```csharp
public sealed record UpdateTransactionInput(
    long? Version,
    Guid? CategoryId,
    long? AmountVnd,
    DateOnly? OccurredOn,
    string? Note);
```

Mở `backend/Expense.Application/Transactions/ExpenseTransactionService.cs` để xem record và service. `long` tương ứng số nguyên có dấu 64 bit. `long?` biểu diễn được cả trường hợp không có giá trị. Nhờ vậy service phân biệt thiếu phiên bản với một phiên bản hợp lệ.

## 4 Chỉ đọc trong sổ của người đăng nhập

Trong `GetAsync`, service gọi `FindOwnedBookAsync(ownerId, ct)` để lấy sổ rồi chuyển `book.Id` xuống repository. Mở `ExpenseTransactionRepository.cs` và đọc điều kiện sau.

```csharp
public Task<ExpenseTransaction?> FindByIdAsync(
    Guid bookId, Guid id, CancellationToken ct) =>
    db.Transactions.AsNoTracking().SingleOrDefaultAsync(
        x => x.BookId == bookId && x.Id == id && x.DeletedAt == null,
        ct);
```

Đọc `?? throw` trong service như nhánh kiểm tra kết quả rỗng trong C. Nếu không tìm thấy, hàm dừng tại đó. B dùng ID của A cũng nhận 404 như khi ID không tồn tại. Body không có trường cho phép chọn sổ.

## 5 Service kiểm dữ liệu trước khi ghi

Trong `ExpenseTransactionService.cs`, lần theo `UpdateAsync`. Dòng đầu tái sử dụng đúng đường đọc đã kiểm quyền ở trang trước. Dừng ở `CheckVersion` để so phiên bản người dùng đã thấy với phiên bản vừa đọc.

```csharp
public async Task<ExpenseTransaction> UpdateAsync(
    Guid ownerId, Guid id, UpdateTransactionInput input, CancellationToken ct)
{
    var row = await GetAsync(ownerId, id, ct);
    CheckVersion(row, input.Version);
    var (categoryId, amount, occurredOn, note) = ValidateFields(
        input.CategoryId, input.AmountVnd, input.OccurredOn, input.Note);
    await RequireCategoryAsync(row.BookId, categoryId, row.Kind, ct);

    row.CategoryId = categoryId;
    row.AmountVnd = amount;
    row.OccurredOn = occurredOn;
    row.Note = note;
    if (!await repository.TryUpdateAsync(row, ct))
        throw VersionConflict();

    // ExecuteUpdateAsync changes the database, not this detached object.
    row.Version++;
    return row;
}
```

`Task<ExpenseTransaction>` có thể hiểu là một công việc sẽ trả về giao dịch. `await` chờ kết quả rồi tiếp tục dòng dưới. Nếu tác vụ chưa xong, luồng xử lý có thể làm việc khác trong lúc chờ. `ct` chuyển tín hiệu hủy từ request xuống lệnh truy vấn.

`ValidateFields` dùng chung cho tạo và sửa. Hàm trả một bộ bốn giá trị. Cú pháp `var (...)` tách bộ đó thành biến cục bộ, tương tự đọc bốn trường từ một struct kết quả.

- Số tiền là số nguyên từ 1 đến 999.999.999đ. Ngày giao dịch không được sau hôm nay theo giờ Việt Nam.
- Ghi chú bỏ khoảng trắng hai đầu rồi kiểm giới hạn 500 ký tự. Danh mục phải có mã hợp lệ, còn hoạt động, thuộc cùng sổ và cùng loại với giao dịch.

```csharp
private async Task RequireCategoryAsync(
    Guid bookId, Guid categoryId, CategoryKind kind, CancellationToken ct)
{
    if (await repository.FindActiveCategoryAsync(
            bookId, categoryId, kind, ct) is null)
        throw new AppException(
            "invalid_category",
            "Danh mục không hợp lệ cho loại giao dịch này.",
            409);
}
```

**Vì sao giữ nguyên loại?** Người dùng sửa một khoản Chi thì danh mục mới cũng phải là Chi. `row.Kind` lấy từ DB. `BookId`, `CreatedById`, `OperationId` và `CreatedAt` vẫn giữ giá trị lúc tạo. Gửi danh mục Thu cho khoản Chi trả `409 invalid_category`.

## 6 Hai cửa sổ cùng sửa một phiên bản

Service kiểm tra phiên bản ngay khi đọc xong giao dịch.

```csharp
private static void CheckVersion(ExpenseTransaction row, long? version)
{
    if (version is null or < 1)
        throw new AppException(
            "invalid_version", "Cần phiên bản giao dịch là số nguyên dương.");

    if (row.Version != version)
        throw VersionConflict();
}
```

Mở `backend/Expense.Infrastructure/Persistence/ExpenseTransactionRepository.cs`. Interface trong Application khai báo thao tác. Lớp ở Infrastructure triển khai bằng EF Core. Trong C, có thể hình dung interface như một bảng chữ ký hàm mà bên gọi biết cách sử dụng.

```csharp
private IQueryable<ExpenseTransaction> MatchingVersion(ExpenseTransaction row) =>
    db.Transactions.Where(x =>
        x.BookId == row.BookId && x.Id == row.Id &&
        x.DeletedAt == null && x.Version == row.Version);

public async Task<bool> TryUpdateAsync(
    ExpenseTransaction row, CancellationToken ct) =>
    await MatchingVersion(row).ExecuteUpdateAsync(set => set
        .SetProperty(x => x.CategoryId, row.CategoryId)
        .SetProperty(x => x.AmountVnd, row.AmountVnd)
        .SetProperty(x => x.OccurredOn, row.OccurredOn)
        .SetProperty(x => x.Note, row.Note)
        .SetProperty(x => x.Version, x => x.Version + 1), ct) == 1;

public async Task<bool> TrySoftDeleteAsync(
    ExpenseTransaction row, DateTimeOffset deletedAt, CancellationToken ct) =>
    await MatchingVersion(row).ExecuteUpdateAsync(set => set
        .SetProperty(x => x.DeletedAt, deletedAt)
        .SetProperty(x => x.Version, x => x.Version + 1), ct) == 1;
```

`MatchingVersion` mới mô tả các điều kiện. Khi gọi `ExecuteUpdateAsync`, EF Core gửi một lệnh UPDATE. Có thể đọc phần quan trọng của lệnh sửa theo SQL minh họa dưới đây. Ví dụ rút gọn còn trường tiền và phiên bản.

```sql
UPDATE Transactions
SET AmountVnd = 60000, Version = Version + 1
WHERE BookId = @book AND Id = @id
  AND DeletedAt IS NULL AND Version = 1;
```

| Thời điểm | Điều gì xảy ra |
| --- | --- |
| Hai cửa sổ cùng mở | Cả hai đọc phiên bản 1 và đều có thể qua CheckVersion. |
| Cửa sổ thứ nhất lưu | Một dòng khớp. DB ghi 60.000đ và tăng phiên bản lên 2. |
| Cửa sổ thứ hai lưu | Điều kiện phiên bản 1 không còn khớp. Số dòng ghi bằng 0. Service trả 409. |

**Điểm dễ nhầm khi học từ C.** Kiểm trước rồi ghi sau để hở một khoảng thời gian. Điều kiện ngay trong UPDATE chặn lần ghi đến muộn. `row.Version++` trong service chỉ cập nhật đối tượng dùng làm phản hồi vì dòng đọc bằng `AsNoTracking()`. SQLite đã tăng phiên bản đúng một lần. Không gọi thêm `SaveChangesAsync`.

## 7 Xóa mềm và gửi lại yêu cầu cũ

Xóa cũng cần quyền trên sổ và phiên bản hiện tại. Repository ghi giờ UTC vào `DeletedAt` và tăng `Version`. Migration `AddCategoriesAndTransactions` đã tạo cả hai cột.

```csharp
public async Task DeleteAsync(
    Guid ownerId, Guid id, long? version, CancellationToken ct)
{
    var row = await GetAsync(ownerId, id, ct);
    CheckVersion(row, version);
    if (!await repository.TrySoftDeleteAsync(row, clock.GetUtcNow(), ct))
        throw VersionConflict();
}
```

`OperationId` nhận diện lần **tạo** giao dịch. `Version` nhận diện trạng thái đang **sửa hoặc xóa**. `FindByOperationAsync` vẫn tìm cả dòng đã xóa để giữ mã lần ghi. `ResolveReplay` trả `409 operation_conflict` nếu gửi lại POST của dòng đó. Lịch sử và chi tiết chỉ đọc dòng còn hiệu lực.

## 8 Dashboard tính số dư từ những dòng nào

Mở `backend/Expense.Api/Controllers/DashboardController.cs`. Đường GET này truy vấn trực tiếp `ExpenseDbContext`. Tập `active` giới hạn trong sổ hiện tại và loại dòng có `DeletedAt`. Tổng Thu, tổng Chi, số lượng và năm khoản gần đây đều lấy từ tập này.

```csharp
long? currentBalanceVnd = null;
if (book.OpeningAmountVnd is { } opening && book.TrackingStartOn is { } startOn)
{
    var fromStart = active.Where(x => x.OccurredOn >= startOn);
    var earned = await fromStart.Where(x => x.Kind == CategoryKind.Income)
        .SumAsync(x => x.AmountVnd, ct);
    var spent = await fromStart.Where(x => x.Kind == CategoryKind.Expense)
        .SumAsync(x => x.AmountVnd, ct);
    currentBalanceVnd = checked(opening + earned - spent);
}
```

Nếu chưa có mốc, số dư hiện tại là `null`. Khi đã có mốc, ngày bắt đầu được tính vào số dư. `checked` yêu cầu C# báo lỗi nếu phép tính vượt giới hạn kiểu số. Hãy thử từng dòng theo thứ tự với số dư ban đầu 1.000.000đ.

| Sau thao tác | Tổng Thu và Chi toàn lịch sử cùng số dư hiện tại |
| --- | --- |
| Ghi Thu 200.000đ và Chi 45.000đ | Thu 200.000đ, Chi 45.000đ. Còn 1.155.000đ. |
| Sửa Chi thành 60.000đ | Thu 200.000đ, Chi 60.000đ. Còn 1.140.000đ. |
| Sửa Thu thành 250.000đ trước mốc một ngày | Thu 250.000đ, Chi 60.000đ. Còn 940.000đ. |
| Đưa Thu về đúng ngày mốc | Thu 250.000đ, Chi 60.000đ. Còn 1.190.000đ. |
| Xóa Chi rồi xóa Thu | Còn 1.250.000đ, sau đó về 1.000.000đ. |

Bộ lọc lịch sử chỉ thay đổi danh sách đang xem. Số dư vẫn tính từ mốc của sổ.

## 9 Mobile giữ phiên bản người dùng đã thấy

Mở `mobile/App.tsx`. Tìm `transactions.map`, theo nút **Sửa** đến `startEdit`. Form giữ số tiền ở dạng chuỗi để người dùng có thể tạm xóa hết chữ số. Phần `...row` sao chép các trường còn lại, gồm cả `version`.

```tsx
function startEdit({ amountVnd, ...row }: Transaction) {
  setEditError('');
  setEdit({ ...row, amount: String(amountVnd) });
}
```

`saveEdit` kiểm số tiền và ngày rồi đổi chuỗi thành số. Khi bấm **Xóa**, `confirmDelete` hiển thị số tiền và ngày để xác nhận. Chỉ nút xác nhận mới gửi DELETE. Hai thao tác đi qua cùng một hàm.

```tsx
async function changeTransaction(change:
  | { method: 'PUT'; id: string; data: Omit<Transaction, 'id' | 'kind'> }
  | { method: 'DELETE'; id: string; version: number }
) {
  if (!session || busy) return;
  const path = `/api/books/me/transactions/${change.id}`;
  setBusy(true);
  setError('');
  setEditError('');
  let message = change.method === 'PUT' ? 'Đã lưu thay đổi.' : 'Đã xóa giao dịch.';
  try {
    if (change.method === 'PUT') {
      await api<Transaction>(path, 'PUT', change.data, session.accessToken);
    } else {
      await api(`${path}?version=${change.version}`, 'DELETE', undefined, session.accessToken);
    }
  } catch (cause) {
    if (cause instanceof HttpError && cause.code === 'version_conflict') {
      message = 'Giao dịch đã thay đổi. Hãy kiểm tra bản mới trước khi thao tác lại.';
    } else if (cause instanceof HttpError && cause.status === 404) {
      message = 'Giao dịch đã bị xóa hoặc không thuộc sổ này.';
    } else if (cause instanceof HttpError && cause.status < 500) {
      if (change.method === 'PUT') setEditError(cause.message);
      else Alert.alert('Chưa xóa được giao dịch', cause.message);
      setBusy(false);
      return;
    } else {
      message = 'Chưa rõ kết quả ghi. Kiểm tra lịch sử trước khi thử lại.';
    }
  }
  setEdit(null);
  await reloadHistory(message);
}
```

Dùng cả mã HTTP và `code` để phân biệt hai lỗi 409. Với danh mục sai, form giữ dữ liệu để sửa. Với phiên bản cũ, app đóng form và tải lại. Tự gửi lại thay đổi kèm phiên bản mới có thể ghi đè nội dung của người vừa lưu.

`refreshData` tải dashboard và trang 1 theo `historyApplied`. Khoản vừa sửa có thể biến mất nếu ngày hoặc danh mục không còn khớp. Nếu ghi đã thành công nhưng tải lại thất bại, app ẩn số dư cũ. Bấm **Tải lại lịch sử và số dư** để xem kết quả.

## 10 Đặt breakpoint và tự kiểm

Mở Rider với startup project `Expense.Api`, chạy Debug rồi mở `/swagger` ở địa chỉ API vừa chạy. Đăng ký hai tài khoản A và B. Trong **Authorize**, dán riêng giá trị accessToken của A. Dùng ID giao dịch và danh mục thuộc sổ A.

| Vị trí dừng | Giá trị cần quan sát |
| --- | --- |
| Controller Update | So `id`, `ownerId` và `input.Version` với request. Đổi token B rồi kiểm lại `ownerId`. |
| Service GetAsync | Xem `book.Id`. Với B, bước đọc dòng của A dừng ở 404 trước khi ghi. |
| Service CheckVersion | Gửi PUT hai lần cùng phiên bản. Lần sau `row.Version` lớn hơn phiên bản gửi lên. |
| Repository TryUpdateAsync | Xem `row.Version` trước UPDATE. Bước qua lệnh và xem nhánh `if` trong service. |
| Service DeleteAsync | Theo `TrySoftDeleteAsync`. Kiểm `DeletedAt` trong SQLite sau khi lệnh kết thúc. |
| DashboardController.Get | So `earned`, `spent`, `currentBalanceVnd` khi đổi ngày qua mốc. |

## 11 Chạy lại bài thử

Từ thư mục gốc repo, chạy ba lệnh đầu trong PowerShell. Biến môi trường trỏ tới DB thử riêng vì bài thử sẽ tạo tài khoản. Chạy hai lệnh cuối ở cửa sổ thứ hai với Node 24.

```powershell
$db = Join-Path $env:TEMP "nep-test-$([guid]::NewGuid()).db"
$env:ConnectionStrings__Default = "Data Source=$db"
.\scripts\start-dev.ps1 -Port 5098
$env:NEP_API_URL = 'http://127.0.0.1:5098'
node .\tests\tx08-smoke.mjs
```

- Không có token nhận 401. Token B đọc, sửa hoặc xóa dòng A nhận 404. Dùng danh mục của B cho dòng A nhận 409. Thiếu phiên bản, số tiền bằng 0 hoặc ngày tương lai nhận 400.
- Trong bài thử, tìm `Promise.all`. Hai PUT cùng phiên bản phải cho một 200 và một 409. Đọc lại dòng, kiểm phiên bản chỉ tăng một lần và số dư khớp lần thắng.
- Xóa xong, GET chi tiết và xóa lại đều nhận 404. Lịch sử, các khoản gần đây và tổng tiền không còn dòng đó. Trong SQLite, chạy truy vấn bên dưới trên đúng DB thử.

```sql
SELECT Id, Version, DeletedAt, AmountVnd FROM Transactions
WHERE DeletedAt IS NOT NULL;
```

**Tự thử trên Android.** Lọc Chi, sửa một khoản sang danh mục khác, kiểm bộ lọc và số dư. Bấm Hủy khi xóa rồi thử xác nhận. Mở cùng giao dịch trên hai máy để kiểm cảnh báo phiên bản cũ. Bundle JavaScript chỉ kiểm bước đóng gói.

