using Expense.Application.Transactions;
using Expense.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class ExpenseTransactionRepository(ExpenseDbContext db) : IExpenseTransactionRepository
{
    public Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct) =>
        db.Books.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerId == ownerId, ct);

    public Task<Category?> FindActiveExpenseCategoryAsync(Guid bookId, Guid categoryId, CancellationToken ct) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.Id == categoryId &&
            x.Kind == CategoryKind.Expense && x.ArchivedAt == null, ct);

    public Task<ExpenseTransaction?> FindByOperationAsync(Guid bookId, Guid operationId, CancellationToken ct) =>
        db.Transactions.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.OperationId == operationId, ct);

    public Task<ExpenseTransaction?> FindByIdAsync(Guid bookId, Guid id, CancellationToken ct) =>
        db.Transactions.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.Id == id && x.DeletedAt == null, ct);

    public async Task<IReadOnlyList<ExpenseTransaction>> ListRecentAsync(Guid bookId, CancellationToken ct) =>
        await db.Transactions.AsNoTracking().Where(x => x.BookId == bookId && x.DeletedAt == null)
            .OrderByDescending(x => x.OccurredOn).ThenByDescending(x => x.Id).Take(20).ToListAsync(ct);

    public async Task<bool> TryAddAsync(ExpenseTransaction transaction, CancellationToken ct)
    {
        db.Transactions.Add(transaction);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            db.Entry(transaction).State = EntityState.Detached;
            return false;
        }
    }
}
