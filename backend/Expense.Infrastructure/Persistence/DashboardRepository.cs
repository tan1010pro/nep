using Expense.Application.Dashboard;
using Expense.Domain;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class DashboardRepository(ExpenseDbContext db) : IDashboardRepository
{
    public async Task<DashboardData?> GetAsync(Guid ownerId, CancellationToken ct)
    {
        var book = await db.Books.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerId == ownerId, ct);
        if (book is null) return null;
        var active = db.Transactions.AsNoTracking().Where(x => x.BookId == book.Id && x.DeletedAt == null);
        var income = await active.Where(x => x.Kind == CategoryKind.Income).SumAsync(x => x.AmountVnd, ct);
        var expense = await active.Where(x => x.Kind == CategoryKind.Expense).SumAsync(x => x.AmountVnd, ct);
        var count = await active.CountAsync(ct);
        var recent = await active.OrderByDescending(x => x.OccurredOn).ThenByDescending(x => x.Id).Take(5).ToListAsync(ct);
        long? balance = null;
        if (book.OpeningAmountVnd is { } opening && book.TrackingStartOn is { } start)
        {
            var tracked = active.Where(x => x.OccurredOn >= start);
            var earned = await tracked.Where(x => x.Kind == CategoryKind.Income).SumAsync(x => x.AmountVnd, ct);
            var spent = await tracked.Where(x => x.Kind == CategoryKind.Expense).SumAsync(x => x.AmountVnd, ct);
            balance = checked(opening + earned - spent);
        }
        return new DashboardData(book, income, expense, balance, count, recent);
    }
}
