using System.Security.Claims;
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
        return Ok(new { book = new { book.Id, book.Name, book.Currency }, income = 0, expense = 0, difference = 0,
            transactionCount = 0, transactions = Array.Empty<object>(), setupStage = "authentication-ready" });
    }
}
