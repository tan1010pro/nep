using Expense.Application.Auth;
using Expense.Domain;

namespace Expense.Application.Transactions;

public sealed record CreateTransactionInput(
    Guid? OperationId,
    Guid? CategoryId,
    long? AmountVnd,
    DateOnly? OccurredOn,
    string? Note);

public sealed record UpdateTransactionInput(
    long? Version,
    Guid? CategoryId,
    long? AmountVnd,
    DateOnly? OccurredOn,
    string? Note);

public sealed record CreateTransactionResult(
    ExpenseTransaction Transaction,
    bool Replayed);

public interface IExpenseTransactionRepository
{
    Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct);

    Task<Category?> FindActiveCategoryAsync(
        Guid bookId, Guid categoryId, CategoryKind kind, CancellationToken ct);

    Task<ExpenseTransaction?> FindByOperationAsync(
        Guid bookId, Guid operationId, CancellationToken ct);

    Task<ExpenseTransaction?> FindByIdAsync(
        Guid bookId, Guid id, CancellationToken ct);

    Task<IReadOnlyList<ExpenseTransaction>> ListHistoryAsync(
        Guid bookId,
        TransactionHistoryQuery query,
        CancellationToken ct);

    Task<bool> TryUpdateAsync(
        ExpenseTransaction row, CancellationToken ct);

    Task<bool> TrySoftDeleteAsync(
        ExpenseTransaction row, DateTimeOffset deletedAt, CancellationToken ct);

    Task<bool> TryAddAsync(
        ExpenseTransaction transaction, CancellationToken ct);
}

public sealed class ExpenseTransactionService(
    IExpenseTransactionRepository repository,
    TimeProvider clock)
{
    public async Task<CreateTransactionResult> CreateAsync(
        Guid ownerId,
        CreateTransactionInput input,
        CategoryKind kind,
        CancellationToken ct)
    {
        if (kind is not (CategoryKind.Income or CategoryKind.Expense))
            throw new AppException(
                "invalid_transaction_kind",
                "Loại giao dịch không hợp lệ.");

        if (input.OperationId is not { } operationId ||
            operationId == Guid.Empty)
            throw new AppException(
                "operation_id_required",
                "Cần mã lần ghi.");

        var (categoryId, amount, occurredOn, note) = ValidateFields(
            input.CategoryId, input.AmountVnd, input.OccurredOn, input.Note);

        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException(
                "book_not_found",
                "Không tìm thấy sổ cá nhân.",
                404);

        var prior = await repository.FindByOperationAsync(
            book.Id, operationId, ct);

        if (prior is not null)
            return ResolveReplay(
                prior, kind, categoryId, amount, occurredOn, note);

        await RequireCategoryAsync(book.Id, categoryId, kind, ct);

        var transaction = new ExpenseTransaction
        {
            BookId = book.Id,
            CategoryId = categoryId,
            CreatedById = ownerId,
            Kind = kind,
            AmountVnd = amount,
            OccurredOn = occurredOn,
            Note = note,
            CreatedAt = clock.GetUtcNow(),
            OperationId = operationId
        };

        if (await repository.TryAddAsync(transaction, ct))
            return new(transaction, false);

        prior = await repository.FindByOperationAsync(
            book.Id, operationId, ct);

        if (prior is not null)
            return ResolveReplay(
                prior, kind, categoryId, amount, occurredOn, note);

        throw new AppException(
            "transaction_conflict",
            "Giao dịch vừa thay đổi. Hãy tải lại.",
            409);
    }

    public async Task<ExpenseTransaction> GetAsync(
        Guid ownerId, Guid id, CancellationToken ct)
    {
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException(
                "book_not_found",
                "Không tìm thấy sổ cá nhân.",
                404);

        return await repository.FindByIdAsync(book.Id, id, ct)
            ?? throw new AppException(
                "transaction_not_found",
                "Không tìm thấy giao dịch.",
                404);
    }

    public async Task<ExpenseTransaction> UpdateAsync(
        Guid ownerId, Guid id, UpdateTransactionInput input, CancellationToken ct)
    {
        var row = await GetAsync(ownerId, id, ct);
        CheckVersion(row, input.Version);
        var (categoryId, amount, occurredOn, note) = ValidateFields(
            input.CategoryId, input.AmountVnd, input.OccurredOn, input.Note);
        if (categoryId != row.CategoryId)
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

    public async Task DeleteAsync(
        Guid ownerId, Guid id, long? version, CancellationToken ct)
    {
        var row = await GetAsync(ownerId, id, ct);
        CheckVersion(row, version);
        if (!await repository.TrySoftDeleteAsync(row, clock.GetUtcNow(), ct))
            throw VersionConflict();
    }

    private static void CheckVersion(ExpenseTransaction row, long? version)
    {
        if (version is null or < 1)
            throw new AppException(
                "invalid_version", "Cần phiên bản giao dịch là số nguyên dương.");

        if (row.Version != version)
            throw VersionConflict();
    }

    private static AppException VersionConflict() => new(
        "version_conflict",
        "Giao dịch vừa thay đổi. Hãy tải lại và kiểm tra trước khi thử lại.",
        409);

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

    private (Guid, long, DateOnly, string) ValidateFields(
        Guid? requestedCategory, long? requestedAmount,
        DateOnly? requestedDate, string? requestedNote)
    {
        if (requestedCategory is not { } categoryId ||
            categoryId == Guid.Empty)
            throw new AppException(
                "category_required",
                "Cần chọn danh mục.");

        if (requestedAmount is not { } amount ||
            amount is < 1 or > 999_999_999)
            throw new AppException(
                "invalid_amount",
                "Số tiền phải từ 1 đến 999.999.999đ.");

        if (requestedDate is not { } occurredOn)
            throw new AppException(
                "date_required",
                "Cần ngày giao dịch.");

        var todayInVietnam = DateOnly.FromDateTime(
            clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).Date);

        if (occurredOn > todayInVietnam)
            throw new AppException(
                "future_date",
                "Không ghi ngày giao dịch ở tương lai.");

        var note = requestedNote?.Trim() ?? "";

        if (note.Length > 500)
            throw new AppException(
                "note_too_long",
                "Ghi chú tối đa 500 ký tự.");

        return (categoryId, amount, occurredOn, note);
    }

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
                "book_not_found",
                "Không tìm thấy sổ cá nhân.",
                404);

        var rows = await repository.ListHistoryAsync(book.Id, query, ct);

        return new TransactionHistoryPage(
            rows.Take(query.PageSize).ToArray(),
            query.Page,
            query.PageSize,
            rows.Count > query.PageSize);
    }

    private static CreateTransactionResult ResolveReplay(
        ExpenseTransaction prior,
        CategoryKind kind,
        Guid categoryId,
        long amount,
        DateOnly occurredOn,
        string note)
    {
        if (prior.DeletedAt is not null)
            throw new AppException(
                "operation_conflict",
                "Mã lần ghi thuộc giao dịch đã xóa.",
                409);

        if (prior.Kind != kind ||
            prior.CategoryId != categoryId ||
            prior.AmountVnd != amount ||
            prior.OccurredOn != occurredOn ||
            prior.Note != note)
            throw new AppException(
                "operation_conflict",
                "Mã lần ghi đã dùng với dữ liệu khác.",
                409);

        return new(prior, true);
    }
}
