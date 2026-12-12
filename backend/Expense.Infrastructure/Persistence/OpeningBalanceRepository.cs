using Expense.Application.Books;
using Expense.Domain;
using Microsoft.EntityFrameworkCore;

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

    public Task<Book?> FindByOwnerAsync(Guid ownerId, CancellationToken ct) =>
        db.Books.AsNoTracking().SingleOrDefaultAsync(book => book.OwnerId == ownerId, ct);
}
