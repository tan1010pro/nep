using System.Security.Claims;
using Expense.Application.Family;
using Expense.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/family-books")]
public sealed class FamilyBooksController(
    FamilyService family) : ControllerBase
{
    private Guid UserId =>
        Guid.Parse(User.FindFirstValue("sub")!);

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var books = await family.ListBooksAsync(UserId, ct);
        return Ok(books);
    }

    [HttpPost]
    public async Task<IActionResult> Create(
        FamilyBookInput input, CancellationToken ct)
    {
        var result = await family.CreateBookAsync(UserId, input, ct);
        var body = new
        {
            result.Item.Id,
            result.Item.Name,
            role = "Owner",
            result.Replayed
        };
        return result.Replayed ? Ok(body) : StatusCode(201, body);
    }

    [HttpGet("{bookId:guid}/members")]
    public async Task<IActionResult> Members(Guid bookId, CancellationToken ct)
    {
        var members = await family.ListMembersAsync(UserId, bookId, ct);
        return Ok(members);
    }

    [HttpPost("{bookId:guid}/members")]
    public async Task<IActionResult> AddMember(
        Guid bookId, AddFamilyMemberInput input, CancellationToken ct)
    {
        await family.AddMemberAsync(UserId, bookId, input, ct);
        return NoContent();
    }

    [HttpGet("{bookId:guid}/transactions")]
    public async Task<IActionResult> Transactions(Guid bookId, CancellationToken ct)
    {
        var rows = await family.ListTransactionsAsync(UserId, bookId, ct);
        return Ok(rows.Select(x => View(x, false)));
    }

    [HttpPost("{bookId:guid}/transactions")]
    public async Task<IActionResult> AddTransaction(
        Guid bookId, FamilyTransactionInput input, CancellationToken ct)
    {
        var result = await family.AddTransactionAsync(UserId, bookId, input, ct);
        var body = View(result.Item, result.Replayed);
        return result.Replayed ? Ok(body) : StatusCode(201, body);
    }

    private static object View(FamilyTransaction row, bool replayed) => new
    {
        row.Id,
        row.BookId,
        row.CreatedById,
        kind = row.Kind.ToString(),
        row.AmountVnd,
        row.OccurredOn,
        row.Note,
        replayed
    };
}
