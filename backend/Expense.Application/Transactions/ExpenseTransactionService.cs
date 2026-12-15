using Expense.Application.Auth;
using Expense.Domain;

namespace Expense.Application.Transactions;

public sealed record CreateExpenseInput(Guid? OperationId, Guid? CategoryId, long? AmountVnd,
    DateOnly? OccurredOn, string? Note);
public sealed record CreateExpenseResult(ExpenseTransaction Transaction, bool Replayed);

public interface IExpenseTransactionRepository
{
    Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct);
    Task<Category?> FindActiveExpenseCategoryAsync(Guid bookId, Guid categoryId, CancellationToken ct);
    Task<ExpenseTransaction?> FindByOperationAsync(Guid bookId, Guid operationId, CancellationToken ct);
    Task<ExpenseTransaction?> FindByIdAsync(Guid bookId, Guid id, CancellationToken ct);
    Task<IReadOnlyList<ExpenseTransaction>> ListRecentAsync(Guid bookId, CancellationToken ct);
    Task<bool> TryAddAsync(ExpenseTransaction transaction, CancellationToken ct);
}

public sealed class ExpenseTransactionService(IExpenseTransactionRepository repository, TimeProvider clock)
{
    public async Task<CreateExpenseResult> CreateAsync(Guid ownerId, CreateExpenseInput input, CancellationToken ct)
    {
        if (input.OperationId is not { } operationId || operationId == Guid.Empty)
            throw new AppException("operation_id_required", "Cần mã lần ghi.");
        if (input.CategoryId is not { } categoryId || categoryId == Guid.Empty)
            throw new AppException("category_required", "Cần chọn danh mục Chi.");
        if (input.AmountVnd is not { } amount || amount is < 1 or > 999_999_999)
            throw new AppException("invalid_amount", "Số tiền phải từ 1 đến 999.999.999đ.");
        if (input.OccurredOn is not { } occurredOn)
            throw new AppException("date_required", "Cần ngày giao dịch.");
        var todayInVietnam = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).Date);
        if (occurredOn > todayInVietnam)
            throw new AppException("future_date", "Không ghi ngày giao dịch ở tương lai.");
        var note = input.Note?.Trim() ?? "";
        if (note.Length > 500)
            throw new AppException("note_too_long", "Ghi chú tối đa 500 ký tự.");

        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
        var prior = await repository.FindByOperationAsync(book.Id, operationId, ct);
        if (prior is not null) return ResolveReplay(prior, categoryId, amount, occurredOn, note);
        if (await repository.FindActiveExpenseCategoryAsync(book.Id, categoryId, ct) is null)
            throw new AppException("invalid_expense_category", "Danh mục Chi không còn hợp lệ trong sổ này.", 409);

        var transaction = new ExpenseTransaction
        {
            BookId = book.Id, CategoryId = categoryId, CreatedById = ownerId,
            Kind = CategoryKind.Expense, AmountVnd = amount, OccurredOn = occurredOn,
            Note = note, CreatedAt = clock.GetUtcNow(), OperationId = operationId
        };
        if (await repository.TryAddAsync(transaction, ct)) return new(transaction, false);

        // The unique index resolves a concurrent retry; the service returns the original result.
        prior = await repository.FindByOperationAsync(book.Id, operationId, ct);
        if (prior is not null) return ResolveReplay(prior, categoryId, amount, occurredOn, note);
        throw new AppException("expense_conflict", "Khoản Chi vừa thay đổi. Hãy tải lại.", 409);
    }

    public async Task<ExpenseTransaction> GetAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
        return await repository.FindByIdAsync(book.Id, id, ct)
            ?? throw new AppException("transaction_not_found", "Không tìm thấy khoản Chi.", 404);
    }

    public async Task<IReadOnlyList<ExpenseTransaction>> ListRecentAsync(Guid ownerId, CancellationToken ct)
    {
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
        return await repository.ListRecentAsync(book.Id, ct);
    }

    private static CreateExpenseResult ResolveReplay(ExpenseTransaction prior, Guid categoryId,
        long amount, DateOnly occurredOn, string note)
    {
        if (prior.Kind != CategoryKind.Expense || prior.CategoryId != categoryId ||
            prior.AmountVnd != amount || prior.OccurredOn != occurredOn || prior.Note != note)
            throw new AppException("operation_conflict", "Mã lần ghi đã dùng với dữ liệu khác.", 409);
        return new(prior, true);
    }
}
