using System.Security.Claims;
using Expense.Application.Dashboard;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/dashboard")]
public sealed class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var userId = Guid.Parse(User.FindFirstValue("sub")!);
        var data = await dashboard.GetAsync(userId, ct);
        var book = data.Book;
        return Ok(new
        {
            book = new { book.Id, book.Name, book.Currency, book.OpeningAmountVnd, book.TrackingStartOn },
            income = data.Income,
            expense = data.Expense,
            difference = data.Income - data.Expense,
            currentBalanceVnd = data.CurrentBalanceVnd,
            transactionCount = data.TransactionCount,
            transactions = data.Transactions.Select(x => new
            {
                x.Id, x.CategoryId, kind = x.Kind.ToString(), x.AmountVnd, x.OccurredOn, x.Note, x.Version
            }),
            setupStage = book.OpeningAmountVnd is null ? "opening-balance-needed" : "transactions-ready"
        });
    }
}
