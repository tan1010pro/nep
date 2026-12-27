# Nếp — Buổi 7: lịch sử giao dịch và bộ lọc

Tài liệu học và tra cứu code. Căn cứ: repo `C:\prj\expense` ngày 19/12/2026. Code buổi 7 đã được chép vào backend và mobile. Build .NET, TypeScript, lint, bundle Android và bài thử API với hai tài khoản đều qua. Các file code buổi 6 và buổi 7 đang là thay đổi chưa commit.

## 1. Cuối buổi này bạn làm được gì?

- Xem lịch sử theo khoảng ngày, Thu/Chi và danh mục.
- Màn mobile lấy 20 giao dịch mỗi lần. Nút “Xem thêm” lấy trang tiếp theo.
- Chỉ xem giao dịch trong sổ cá nhân của tài khoản đăng nhập.
- Bộ lọc sai được báo lỗi rõ ràng; giao dịch đã xóa mềm không xuất hiện.

Ví dụ: `GET /api/books/me/transactions?from=2026-12-01&to=2026-12-18&kind=Expense&page=1&pageSize=20`. Hai ngày `from` và `to` đều được tính trong kết quả. Không truyền bộ lọc nghĩa là xem mọi loại và mọi ngày. `kind` nhận `Income` hoặc `Expense`.

Kết quả dự kiến:

```json
{
  "items": [
    { "id": "...", "kind": "Expense", "amountVnd": 45000, "occurredOn": "2026-12-18", "categoryId": "...", "note": "Ăn trưa" }
  ],
  "page": 1,
  "pageSize": 20,
  "hasMore": false
}
```

`items` chỉ minh họa các trường quan trọng; mỗi giao dịch còn có `bookId`, `createdAt` và `replayed` như API hiện tại. Khi đổi từ mảng sang đối tượng trang, mobile cũng phải đổi cách đọc response.

## 2. Bức tranh luồng chạy

1. Mobile ghép query string từ bộ lọc rồi gọi `GET /api/books/me/transactions` kèm access token.
2. `[Authorize]` chặn người chưa đăng nhập. Controller đọc query và `sub` trong token.
3. Service kiểm tra trang, kích thước trang, khoảng ngày, loại và danh mục; tìm sổ của `ownerId`.
4. Repository luôn thêm điều kiện `BookId == book.Id` và `DeletedAt == null`, sau đó thêm bộ lọc, sắp xếp và lấy đúng một trang.
5. Service xem có phần tử thứ 21 không để đặt `hasMore`. Controller chuyển các giao dịch thành JSON. Mobile hiển thị và cho bấm “Xem thêm”.

Điểm cần nhớ: `categoryId` trong URL chỉ là **điều kiện lọc**, không phải quyền truy cập. Quyền được giới hạn bởi sổ tìm từ người đăng nhập. Nếu đưa ID danh mục của sổ khác, truy vấn trong sổ của mình không khớp và trả mảng rỗng.

## 3. Backend — tạo kiểu dữ liệu cho câu hỏi và câu trả lời

Tạo `backend/Expense.Application/Transactions/TransactionHistoryQuery.cs`:

```csharp
using Expense.Domain;

namespace Expense.Application.Transactions;

public sealed record TransactionHistoryQuery(
    DateOnly? From,
    DateOnly? To,
    CategoryKind? Kind,
    Guid? CategoryId,
    int Page = 1,
    int PageSize = 20);

public sealed record TransactionHistoryPage(
    IReadOnlyList<ExpenseTransaction> Items,
    int Page,
    int PageSize,
    bool HasMore);
```

`?` cho phép bỏ trống một bộ lọc. `Page` bắt đầu từ 1. `HasMore` là tín hiệu cho nút “Xem thêm”. Hai record này nằm ở Application vì chúng mô tả yêu cầu và kết quả nghiệp vụ, chưa dính SQL hay giao diện.

## 4. Backend — đổi interface và service

Trong `backend/Expense.Application/Transactions/ExpenseTransactionService.cs`, tìm khai báo `IExpenseTransactionRepository`. **Thay** phương thức `ListRecentAsync` trong interface bằng:

```csharp
Task<IReadOnlyList<ExpenseTransaction>> ListHistoryAsync(
    Guid bookId,
    TransactionHistoryQuery query,
    CancellationToken ct);
```

Trong cùng file, **thay** toàn bộ phương thức `ListRecentAsync` của `ExpenseTransactionService` bằng:

```csharp
public async Task<TransactionHistoryPage> ListHistoryAsync(
    Guid ownerId,
    TransactionHistoryQuery query,
    CancellationToken ct)
{
    if (query.Page is < 1 or > 10_000)
        throw new AppException(
            "invalid_page", "Trang phải từ 1 đến 10.000.");

    if (query.PageSize is < 1 or > 50)
        throw new AppException(
            "invalid_page_size", "Mỗi trang cần từ 1 đến 50 giao dịch.");

    if (query.From is { } from && query.To is { } to && from > to)
        throw new AppException(
            "invalid_date_range", "Ngày bắt đầu phải trước hoặc bằng ngày kết thúc.");

    if (query.Kind is { } kind &&
        kind is not (CategoryKind.Income or CategoryKind.Expense))
        throw new AppException(
            "invalid_transaction_kind", "Loại phải là Income hoặc Expense.");

    if (query.CategoryId == Guid.Empty)
        throw new AppException(
            "invalid_category", "Mã danh mục không hợp lệ.");

    var book = await repository.FindOwnedBookAsync(ownerId, ct)
        ?? throw new AppException(
            "book_not_found", "Không tìm thấy sổ cá nhân.", 404);

    var rows = await repository.ListHistoryAsync(book.Id, query, ct);

    return new TransactionHistoryPage(
        rows.Take(query.PageSize).ToArray(),
        query.Page,
        query.PageSize,
        rows.Count > query.PageSize);
}
```

Đọc từ trên xuống: kiểm đầu vào trước; tìm sổ thuộc `ownerId`; đưa `book.Id` vào repository; lấy tối đa `PageSize` mục để trả và dùng mục dư ra để tính `HasMore`. Giới hạn `Page <= 10_000` và `PageSize <= 50` cũng giữ phép nhân của `Skip` trong phạm vi an toàn.

## 5. Backend — truy vấn DB

Trong `backend/Expense.Infrastructure/Persistence/ExpenseTransactionRepository.cs`, **thay** phương thức `ListRecentAsync` bằng:

```csharp
public async Task<IReadOnlyList<ExpenseTransaction>> ListHistoryAsync(
    Guid bookId,
    TransactionHistoryQuery query,
    CancellationToken ct)
{
    var rows = db.Transactions.AsNoTracking()
        .Where(x => x.BookId == bookId && x.DeletedAt == null);

    if (query.From is { } from)
        rows = rows.Where(x => x.OccurredOn >= from);

    if (query.To is { } to)
        rows = rows.Where(x => x.OccurredOn <= to);

    if (query.Kind is { } kind)
        rows = rows.Where(x => x.Kind == kind);

    if (query.CategoryId is { } categoryId)
        rows = rows.Where(x => x.CategoryId == categoryId);

    return await rows
        .OrderByDescending(x => x.OccurredOn)
        .ThenByDescending(x => x.Id)
        .Skip((query.Page - 1) * query.PageSize)
        .Take(query.PageSize + 1)
        .ToListAsync(ct);
}
```

`AsNoTracking()` vì đây là màn đọc, không sửa record. Các `Where` ghép thành một truy vấn SQL khi gọi `ToListAsync`. `OrderBy` đặt ngày mới trước; `ThenBy` dùng ID làm mốc phụ khi nhiều giao dịch cùng ngày, nên thứ tự không ngẫu nhiên. `Skip` bỏ các trang trước. `Take(PageSize + 1)` lấy thêm **một** record để biết còn trang sau. Repo đã có index `(BookId, OccurredOn, Id)`, nên buổi này không cần migration.

Ví dụ có 45 giao dịch và `PageSize = 20`: trang 1 lấy 21 từ DB, trả 20 và `hasMore = true`; trang 2 tương tự; trang 3 trả 5 và `hasMore = false`. Không chạy thêm truy vấn `COUNT(*)`.

## 6. Backend — endpoint GET

Trong `backend/Expense.Api/Controllers/TransactionsController.cs`, bên trong class controller, thêm kiểu nhận query:

```csharp
public sealed class HistoryRequest
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public CategoryKind? Kind { get; set; }
    public Guid? CategoryId { get; set; }
    public int Page { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}
```

Sau đó **thay** phương thức `List(CancellationToken ct)` hiện có bằng:

```csharp
[HttpGet]
public async Task<IActionResult> List(
    [FromQuery] HistoryRequest request,
    CancellationToken ct)
{
    var ownerId = Guid.Parse(User.FindFirstValue("sub")!);

    var result = await transactions.ListHistoryAsync(
        ownerId,
        new TransactionHistoryQuery(
            request.From,
            request.To,
            request.Kind,
            request.CategoryId,
            request.Page,
            request.PageSize),
        ct);

    return Ok(new
    {
        items = result.Items.Select(x => View(x, false)),
        result.Page,
        result.PageSize,
        result.HasMore
    });
}
```

`[FromQuery]` đọc phần sau dấu `?` trong URL. Controller không tự nhận `BookId`; nó dùng `sub` trong token, rồi service tìm sổ. `GET /{id}` và hai endpoint POST của buổi trước giữ nguyên. Khi đã dán xong cả ba bước backend, chạy `./scripts/check-dev.ps1` ở gốc repo.

## 7. Mobile — đổi cách nhận response

Trong `mobile/App.tsx`, ngay dưới `type Transaction`, thêm:

```tsx
type TransactionHistoryPage = {
  items: Transaction[];
  page: number;
  pageSize: number;
  hasMore: boolean;
};

type HistoryFilter = {
  from: string;
  to: string;
  kind: 'All' | 'Income' | 'Expense';
  categoryId: string | null;
};

const emptyHistoryFilter: HistoryFilter = {
  from: '',
  to: '',
  kind: 'All',
  categoryId: null,
};

function historyPath(filter: HistoryFilter, page: number) {
  const parts = [`page=${page}`, 'pageSize=20'];
  if (filter.from) parts.push(`from=${encodeURIComponent(filter.from)}`);
  if (filter.to) parts.push(`to=${encodeURIComponent(filter.to)}`);
  if (filter.kind !== 'All') parts.push(`kind=${filter.kind}`);
  if (filter.categoryId) parts.push(`categoryId=${filter.categoryId}`);
  return `/api/books/me/transactions?${parts.join('&')}`;
}
```

`historyPath` chỉ ghép URL. `encodeURIComponent` bảo đảm chữ trong ô ngày được mã hóa an toàn khi đưa vào query string. Dữ liệu nhập đang sửa (`draft`) sẽ được giữ riêng với bộ lọc đã dùng cho danh sách (`applied`).

## 8. Mobile — state và tải lại trang đầu

Trong `App()`, ngay dưới `transactions`, thêm:

```tsx
const [historyDraft, setHistoryDraft] =
  useState<HistoryFilter>(emptyHistoryFilter);
const [historyApplied, setHistoryApplied] =
  useState<HistoryFilter>(emptyHistoryFilter);
const [historyPage, setHistoryPage] = useState(1);
const [historyHasMore, setHistoryHasMore] = useState(false);
```

Trong `refreshData`, **thay** `api<Transaction[]>('/api/books/me/transactions', ...)` bằng:

```tsx
api<TransactionHistoryPage>(
  historyPath(historyApplied, 1),
  'GET',
  undefined,
  token,
),
```

Đổi biến cuối trong destructuring từ `recent` thành `firstPage`. Cuối `refreshData`, **thay** `setTransactions(recent)` bằng:

```tsx
setTransactions(firstPage.items);
setHistoryPage(1);
setHistoryHasMore(firstPage.hasMore);
```

Như vậy sau khi ghi Thu/Chi, dữ liệu được tải lại từ trang 1 theo bộ lọc đang áp dụng. Giao dịch mới có thể không hiện nếu nó nằm ngoài bộ lọc; đó là kết quả đúng của bộ lọc.

## 9. Mobile — nút “Áp dụng” và “Xem thêm”

Trong `App()`, đặt hai hàm sau ngay trước `logout()`:

```tsx
async function applyHistory() {
  if (!session) return;

  const filter: HistoryFilter = {
    ...historyDraft,
    from: historyDraft.from.trim(),
    to: historyDraft.to.trim(),
  };

  if (
    (filter.from && !/^\d{4}-\d{2}-\d{2}$/.test(filter.from)) ||
    (filter.to && !/^\d{4}-\d{2}-\d{2}$/.test(filter.to)) ||
    (filter.from && filter.to && filter.from > filter.to)
  ) {
    setError('Nhập khoảng ngày YYYY-MM-DD hợp lệ. Ngày đầu không được sau ngày cuối.');
    return;
  }

  setBusy(true);
  setError('');
  try {
    const firstPage = await api<TransactionHistoryPage>(
      historyPath(filter, 1), 'GET', undefined, session.accessToken,
    );
    setTransactions(firstPage.items);
    setHistoryPage(1);
    setHistoryHasMore(firstPage.hasMore);
    setHistoryApplied(filter);
  } catch (cause) {
    setError(cause instanceof Error ? cause.message : 'Không tải được lịch sử.');
  } finally {
    setBusy(false);
  }
}

async function loadMoreHistory() {
  if (!session || !historyHasMore || busy) return;

  const nextPage = historyPage + 1;
  setBusy(true);
  setError('');
  try {
    const next = await api<TransactionHistoryPage>(
      historyPath(historyApplied, nextPage),
      'GET', undefined, session.accessToken,
    );
    setTransactions(current => [...current, ...next.items]);
    setHistoryPage(nextPage);
    setHistoryHasMore(next.hasMore);
  } catch (cause) {
    setError(cause instanceof Error ? cause.message : 'Không tải được trang tiếp.');
  } finally {
    setBusy(false);
  }
}
```

`applyHistory` luôn quay về trang 1 vì bộ lọc đã đổi. `loadMoreHistory` nối các record mới vào mảng cũ. Nó dùng `historyApplied`, nên người dùng gõ dở một ngày khác cũng không làm trang 2 lấy nhầm bộ lọc.

## 10. Mobile — giao diện bộ lọc

Tìm dòng `<Text style={styles.heading}>Gần đây</Text>` và **thay riêng dòng đó** bằng đoạn này. Giữ nguyên phần `{transactions.length === 0 ...}` và `{transactions.map(...)}` bên dưới.

```tsx
<Text style={styles.heading}>Lịch sử giao dịch</Text>

<TextInput
  style={styles.input}
  placeholder="Từ ngày (YYYY-MM-DD)"
  value={historyDraft.from}
  onChangeText={from => setHistoryDraft(current => ({ ...current, from }))}
  editable={!busy}
/>
<TextInput
  style={styles.input}
  placeholder="Đến ngày (YYYY-MM-DD)"
  value={historyDraft.to}
  onChangeText={to => setHistoryDraft(current => ({ ...current, to }))}
  editable={!busy}
/>

<View style={styles.choices}>
  {(['All', 'Income', 'Expense'] as const).map(kind => (
    <Pressable
      key={kind}
      disabled={busy}
      style={[styles.choice, historyDraft.kind === kind && styles.choiceSelected]}
      onPress={() => setHistoryDraft(current => ({
        ...current, kind, categoryId: null,
      }))}
    >
      <Text>{kind === 'All' ? 'Tất cả' : kind === 'Income' ? 'Thu' : 'Chi'}</Text>
    </Pressable>
  ))}
</View>

<Text style={styles.label}>Danh mục trong lịch sử</Text>
<View style={styles.choices}>
  <Pressable
    disabled={busy}
    style={[styles.choice, !historyDraft.categoryId && styles.choiceSelected]}
    onPress={() => setHistoryDraft(current => ({ ...current, categoryId: null }))}
  >
    <Text>Tất cả danh mục</Text>
  </Pressable>
  {categories
    .filter(item => historyDraft.kind === 'All' || item.kind === historyDraft.kind)
    .map(item => (
      <Pressable
        key={item.id}
        disabled={busy}
        style={[styles.choice, historyDraft.categoryId === item.id && styles.choiceSelected]}
        onPress={() => setHistoryDraft(current => ({ ...current, categoryId: item.id }))}
      >
        <Text>{item.name}</Text>
      </Pressable>
    ))}
</View>

<Pressable style={styles.button} onPress={applyHistory} disabled={busy}>
  <Text style={styles.buttonText}>Áp dụng bộ lọc</Text>
</Pressable>
```

Sau khối `{transactions.map(item => (...))}`, ngay trước nút Đăng xuất, thêm:

```tsx
{historyHasMore && (
  <Pressable style={styles.button} onPress={loadMoreHistory} disabled={busy}>
    <Text style={styles.buttonText}>Xem thêm</Text>
  </Pressable>
)}
```

Trong `logout()`, ngay sau `setTransactions([])`, thêm:

```tsx
setHistoryDraft(emptyHistoryFilter);
setHistoryApplied(emptyHistoryFilter);
setHistoryPage(1);
setHistoryHasMore(false);
```

Chạy `npm run typecheck` và `npm run lint` trong thư mục `mobile` sau khi dán. Không cần thêm thư viện mobile cho buổi này.

## 11. Debug và tự kiểm

Đặt breakpoint theo đúng đường đi:

1. `TransactionsController.List`: xem `request.From`, `request.Kind`, `request.Page` và `ownerId`.
2. `ExpenseTransactionService.ListHistoryAsync`: kiểm `book.Id` được tìm theo `ownerId`, rồi xem `rows.Count`.
3. `ExpenseTransactionRepository.ListHistoryAsync`: kiểm các `Where` nào được thêm; sau `ToListAsync`, xem `rows` có tối đa 21 phần tử khi `PageSize = 20`.
4. Trong mobile, đặt breakpoint/log ở `applyHistory` và `loadMoreHistory`: xem URL, `items.length`, `hasMore`.

Ca thử tối thiểu:

| Thao tác | Kết quả mong đợi |
| --- | --- |
| Không truyền bộ lọc | Trang 1 tối đa 20 giao dịch mới nhất. |
| `kind=Income` | Chỉ có Thu. |
| `kind=Expense` cùng khoảng ngày | Chỉ có Chi trong hai ngày biên và khoảng giữa. |
| `categoryId` thuộc sổ khác | `items` rỗng; không lộ giao dịch của người khác. |
| `from` sau `to` hoặc `page=0` | HTTP 400. |
| Có 21 giao dịch phù hợp, pageSize=20 | Trang 1 có 20 mục và `hasMore=true`; trang 2 có 1 mục và `hasMore=false`. |
| Ghi một khoản Thu/Chi sau khi áp dụng bộ lọc | Lịch sử tải lại trang 1; dashboard vẫn tính như cũ. |

Swagger: mở endpoint `GET /api/books/me/transactions`, bấm Authorize với token, thử `from`, `to`, `kind`, `categoryId`, `page`, `pageSize`. API cần đăng nhập nên gọi không token phải bị từ chối.

## 12. Vì sao làm thế này?

`Take(PageSize + 1)` cho biết còn trang sau mà không cần đếm toàn bộ lịch sử. `OrderByDescending(OccurredOn).ThenByDescending(Id)` tạo thứ tự ổn định giữa các giao dịch cùng ngày. `BookId` luôn xuất phát từ token, nên bộ lọc trên URL không mở quyền xem sổ khác.

Phân trang theo số trang (`Skip`) dễ học và đủ cho lịch sử cá nhân ban đầu. Nếu có giao dịch mới được thêm trong lúc đang bấm “Xem thêm”, ranh giới trang có thể dịch và một mục có thể lặp hoặc bị bỏ qua. Khi cần lịch sử lớn hoặc dữ liệu thay đổi liên tục, ta sẽ đổi sang phân trang theo mốc giao dịch (cursor). Buổi 7 giữ cách đơn giản để hiểu trọn luồng trước.

Sau buổi này, `GET /api/books/me/transactions` trả **đối tượng có `items`**, thay vì mảng như buổi 6. Nếu mobile chưa đổi mà backend đã đổi, màn hình sẽ lỗi khi gọi `.map` trên response; vì vậy dán backend và mobile trong cùng lượt học.
