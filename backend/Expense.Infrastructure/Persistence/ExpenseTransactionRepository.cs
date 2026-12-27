using Expense.Application.Transactions;
using Expense.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class ExpenseTransactionRepository(ExpenseDbContext db) : IExpenseTransactionRepository
{
    public Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct) =>
        db.Books.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerId == ownerId, ct);

    public Task<Category?> FindActiveCategoryAsync(
        Guid bookId, Guid categoryId, CategoryKind kind, CancellationToken ct) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(
            x => x.BookId == bookId &&
                 x.Id == categoryId &&
                 x.Kind == kind &&
                 x.ArchivedAt == null,
            ct);

    public Task<ExpenseTransaction?> FindByOperationAsync(
        Guid bookId, Guid operationId, CancellationToken ct) =>
        db.Transactions.AsNoTracking().SingleOrDefaultAsync(
            x => x.BookId == bookId && x.OperationId == operationId,
            ct);

    public Task<ExpenseTransaction?> FindByIdAsync(
        Guid bookId, Guid id, CancellationToken ct) =>
        db.Transactions.AsNoTracking().SingleOrDefaultAsync(
            x => x.BookId == bookId && x.Id == id && x.DeletedAt == null,
            ct);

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

    // Compare and increment Version in the same SQL statement.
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

    public async Task<bool> TryAddAsync(
        ExpenseTransaction transaction, CancellationToken ct)
    {
        db.Transactions.Add(transaction);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
            when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            db.Entry(transaction).State = EntityState.Detached;
            return false;
        }
    }
}
