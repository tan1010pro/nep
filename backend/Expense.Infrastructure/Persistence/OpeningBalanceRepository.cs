using Expense.Application.Books;
using Expense.Domain;
using Microsoft.EntityFrameworkCore;
using Expense.Application.Auth;
namespace Expense.Infrastructure.Persistence;



public sealed class OpeningBalanceRepository(ExpenseDbContext db) : IOpeningBalanceRepository
{
    public Task<int> TrySetAsync(Guid ownerId, Guid operationId, long amountVnd, DateOnly startOn, CancellationToken ct) =>
        db.Books
            .Where(book => book.OwnerId == ownerId && book.OpeningAmountVnd == null &&
                           book.TrackingStartOn == null && book.OpeningBalanceOperationId == null)
            .ExecuteUpdateAsync(setters => setters
                .SetProperty(book => book.OpeningAmountVnd, (long?)amountVnd)
                .SetProperty(book => book.TrackingStartOn, (DateOnly?)startOn)
                .SetProperty(book => book.OpeningBalanceOperationId, (Guid?)operationId), ct);

    public Task<int> TryEditAsync(Guid ownerId, long expectedAmount, DateOnly expectedStart, long amount, DateOnly start, CancellationToken ct) =>
        db.Books.Where(b => b.OwnerId == ownerId && b.OpeningAmountVnd == expectedAmount &&
                b.TrackingStartOn == expectedStart)
            .ExecuteUpdateAsync(set => set.SetProperty(b => b.OpeningAmountVnd, (long?)amount)
                .SetProperty(b => b.TrackingStartOn, (DateOnly?)start), ct);

    public Task<Book?> FindByOwnerAsync(Guid ownerId, CancellationToken ct) =>
        db.Books.AsNoTracking().SingleOrDefaultAsync(book => book.OwnerId == ownerId, ct);
}
