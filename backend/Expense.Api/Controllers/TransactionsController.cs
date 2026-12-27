using System.Security.Claims;
using Expense.Application.Transactions;
using Expense.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/books/me/transactions")]
public sealed class TransactionsController(
    ExpenseTransactionService transactions) : ControllerBase
{
    public sealed record CreateTransactionRequest(
        Guid? OperationId,
        Guid? CategoryId,
        long? AmountVnd,
        DateOnly? OccurredOn,
        string? Note);

    public sealed class HistoryRequest
    {
        public DateOnly? From { get; set; }
        public DateOnly? To { get; set; }
        public CategoryKind? Kind { get; set; }
        public Guid? CategoryId { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    [HttpPost]
    public Task<IActionResult> CreateExpense(
        CreateTransactionRequest request,
        CancellationToken ct) =>
        Create(request, CategoryKind.Expense, ct);

    [HttpPost("income")]
    public Task<IActionResult> CreateIncome(
        CreateTransactionRequest request,
        CancellationToken ct) =>
        Create(request, CategoryKind.Income, ct);

    private async Task<IActionResult> Create(
        CreateTransactionRequest request,
        CategoryKind kind,
        CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);

        var result = await transactions.CreateAsync(
            ownerId,
            new CreateTransactionInput(
                request.OperationId,
                request.CategoryId,
                request.AmountVnd,
                request.OccurredOn,
                request.Note),
            kind,
            ct);

        var response = View(result.Transaction, result.Replayed);

        return result.Replayed
            ? Ok(response)
            : Created(
                $"/api/books/me/transactions/{result.Transaction.Id}",
                response);
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(
        Guid id, UpdateTransactionInput input, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var row = await transactions.UpdateAsync(ownerId, id, input, ct);
        return Ok(View(row, false));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(
        Guid id, [FromQuery] long? version, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        await transactions.DeleteAsync(ownerId, id, version, ct);
        return NoContent();
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        return Ok(View(
            await transactions.GetAsync(ownerId, id, ct),
            false));
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] HistoryRequest request,
        CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);

        var result = await transactions.ListHistoryAsync(
            ownerId,
            new TransactionHistoryQuery(
                request.From,
                request.To,
                request.Kind,
                request.CategoryId,
                request.Page,
                request.PageSize),
            ct);

        return Ok(new
        {
            items = result.Items.Select(x => View(x, false)),
            result.Page,
            result.PageSize,
            result.HasMore
        });
    }

    private static object View(
        ExpenseTransaction row,
        bool replayed) => new
        {
            row.Id,
            row.BookId,
            row.CategoryId,
            kind = row.Kind.ToString(),
            row.AmountVnd,
            row.OccurredOn,
            row.Note,
            row.CreatedAt,
            row.Version,
            replayed
        };
}
