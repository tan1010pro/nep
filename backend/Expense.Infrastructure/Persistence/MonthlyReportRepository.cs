using Expense.Application.Reports;

using Microsoft.EntityFrameworkCore;

 

namespace Expense.Infrastructure.Persistence;

 

public sealed class MonthlyReportRepository(ExpenseDbContext db) : IMonthlyReportRepository

{

    public Task<Guid?> FindOwnedBookIdAsync(Guid ownerId, CancellationToken ct) =>

        db.Books.AsNoTracking().Where(x => x.OwnerId == ownerId)

            .Select(x => (Guid?)x.Id).SingleOrDefaultAsync(ct);

 

    public async Task<IReadOnlyList<ReportRow>> ListAsync(Guid bookId,

        DateOnly from, DateOnly until, CancellationToken ct) =>

        await db.Transactions.AsNoTracking()

            .Where(x => x.BookId == bookId && x.DeletedAt == null &&

                        x.OccurredOn >= from && x.OccurredOn < until)

            .Select(x => new ReportRow(x.Kind, x.AmountVnd)).ToListAsync(ct);

}