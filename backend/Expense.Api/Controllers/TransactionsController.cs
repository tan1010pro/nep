using System.Security.Claims;
using Expense.Application.Transactions;
using Expense.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/books/me/transactions")]
public sealed class TransactionsController(ExpenseTransactionService transactions) : ControllerBase
{
    public sealed record CreateExpenseRequest(Guid? OperationId, Guid? CategoryId, long? AmountVnd,
        DateOnly? OccurredOn, string? Note);

    [HttpPost]
    public async Task<IActionResult> Create(CreateExpenseRequest request, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var result = await transactions.CreateAsync(ownerId,
            new(request.OperationId, request.CategoryId, request.AmountVnd, request.OccurredOn, request.Note), ct);
        var response = View(result.Transaction, result.Replayed);
        return result.Replayed ? Ok(response) : Created($"/api/books/me/transactions/{result.Transaction.Id}", response);
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        return Ok(View(await transactions.GetAsync(ownerId, id, ct), false));
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var rows = await transactions.ListRecentAsync(ownerId, ct);
        return Ok(rows.Select(x => View(x, false)));
    }

    private static object View(ExpenseTransaction row, bool replayed) => new
    {
        row.Id, row.BookId, row.CategoryId, kind = row.Kind.ToString(), row.AmountVnd,
        row.OccurredOn, row.Note, row.CreatedAt, replayed
    };
}
