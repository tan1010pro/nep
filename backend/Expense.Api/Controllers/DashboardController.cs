using System.Security.Claims;
using Expense.Domain;
using Expense.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/dashboard")]
public sealed class DashboardController(ExpenseDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue("sub")!);
        var book = await db.Books.AsNoTracking().SingleAsync(x => x.OwnerId == userId, ct);
        var active = db.Transactions.AsNoTracking().Where(x => x.BookId == book.Id && x.DeletedAt == null);
        var income = await active.Where(x => x.Kind == CategoryKind.Income).SumAsync(x => x.AmountVnd, ct);
        var expense = await active.Where(x => x.Kind == CategoryKind.Expense).SumAsync(x => x.AmountVnd, ct);
        var transactionCount = await active.CountAsync(ct);
        var recent = await active.OrderByDescending(x => x.OccurredOn).ThenByDescending(x => x.Id)
            .Take(5).ToListAsync(ct);
        long? currentBalanceVnd = null;
        if (book.OpeningAmountVnd is { } opening && book.TrackingStartOn is { } startOn)
        {
            var fromStart = active.Where(x => x.OccurredOn >= startOn);
            var earned = await fromStart.Where(x => x.Kind == CategoryKind.Income).SumAsync(x => x.AmountVnd, ct);
            var spent = await fromStart.Where(x => x.Kind == CategoryKind.Expense).SumAsync(x => x.AmountVnd, ct);
            currentBalanceVnd = checked(opening + earned - spent);
        }
        return Ok(new
        {
            book = new { book.Id, book.Name, book.Currency, book.OpeningAmountVnd, book.TrackingStartOn },
            income, expense, difference = income - expense, currentBalanceVnd, transactionCount,
            transactions = recent.Select(x => new
            {
                x.Id, x.CategoryId, kind = x.Kind.ToString(), x.AmountVnd, x.OccurredOn, x.Note, x.Version
            }),
            setupStage = book.OpeningAmountVnd is null ? "opening-balance-needed" : "transactions-ready"
        });
    }
}
