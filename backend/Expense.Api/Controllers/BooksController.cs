using System.Security.Claims;
using Expense.Application.Books;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/books/me")]
public sealed class BooksController(OpeningBalanceService openingBalance, IOpeningBalanceRepository books) : ControllerBase
{
    public sealed record SetOpeningBalanceRequest(Guid? OperationId, long? OpeningAmountVnd, DateOnly? TrackingStartOn);

    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var book = await books.FindByOwnerAsync(ownerId, ct);
        return book is null ? NotFound() : Ok(new
        {
            book.Id, book.Name, book.Currency, book.OpeningAmountVnd, book.TrackingStartOn
        });
    }

    [HttpPut("opening-balance/edit")]
    public async Task<IActionResult> EditOpeningBalance(EditOpeningBalanceInput input, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var book = await openingBalance.EditAsync(ownerId, input, ct);
        return Ok(new { book.Id, book.OpeningAmountVnd, book.TrackingStartOn });
    }

    [HttpPut("opening-balance")]
    public async Task<IActionResult> SetOpeningBalance(SetOpeningBalanceRequest request, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var result = await openingBalance.SetAsync(ownerId,
            new(request.OperationId, request.OpeningAmountVnd, request.TrackingStartOn), ct);
        return result.Status switch
        {
            SetOpeningBalanceStatus.Saved or SetOpeningBalanceStatus.Replayed => Ok(new
            {
                bookId = result.Book!.Id,
                result.Book.OpeningAmountVnd,
                result.Book.TrackingStartOn,
                result.Book.OpeningBalanceOperationId,
                replayed = result.Status == SetOpeningBalanceStatus.Replayed
            }),
            SetOpeningBalanceStatus.MissingOperationId => BadRequest(new { code = "operation_id_required" }),
            SetOpeningBalanceStatus.MissingAmount => BadRequest(new { code = "opening_amount_required" }),
            SetOpeningBalanceStatus.NegativeAmount => BadRequest(new { code = "opening_amount_negative" }),
            SetOpeningBalanceStatus.MissingDate => BadRequest(new { code = "tracking_start_required" }),
            SetOpeningBalanceStatus.FutureDate => BadRequest(new { code = "tracking_start_future" }),
            SetOpeningBalanceStatus.BookNotFound => NotFound(new { code = "book_not_found" }),
            SetOpeningBalanceStatus.OperationConflict => Conflict(new { code = "operation_conflict" }),
            _ => Conflict(new { code = "opening_balance_already_configured" })
        };
    }
}
