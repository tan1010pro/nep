using Expense.Domain;

namespace Expense.Application.Books;

public sealed record SetOpeningBalanceInput(Guid? OperationId, long? OpeningAmountVnd, DateOnly? TrackingStartOn);
public enum SetOpeningBalanceStatus { Saved, Replayed, MissingOperationId, MissingAmount, NegativeAmount, MissingDate, FutureDate, BookNotFound, AlreadyConfigured, OperationConflict }
public sealed record SetOpeningBalanceResult(SetOpeningBalanceStatus Status, Book? Book = null);

public interface IOpeningBalanceRepository
{
    Task<int> TrySetAsync(Guid ownerId, Guid operationId, long amountVnd, DateOnly startOn, CancellationToken ct);
    Task<Book?> FindByOwnerAsync(Guid ownerId, CancellationToken ct);
}

public sealed class OpeningBalanceService(IOpeningBalanceRepository repository, TimeProvider clock)
{
    public async Task<SetOpeningBalanceResult> SetAsync(Guid ownerId, SetOpeningBalanceInput input, CancellationToken ct)
    {
        if (input.OperationId is not { } operationId || operationId == Guid.Empty)
            return new(SetOpeningBalanceStatus.MissingOperationId);
        if (input.OpeningAmountVnd is not { } amountVnd)
            return new(SetOpeningBalanceStatus.MissingAmount);
        if (amountVnd < 0)
            return new(SetOpeningBalanceStatus.NegativeAmount);
        if (input.TrackingStartOn is not { } startOn)
            return new(SetOpeningBalanceStatus.MissingDate);
        var todayInVietnam = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).Date);
        if (startOn > todayInVietnam)
            return new(SetOpeningBalanceStatus.FutureDate);

        var rows = await repository.TrySetAsync(ownerId, operationId, amountVnd, startOn, ct);
        var book = await repository.FindByOwnerAsync(ownerId, ct);
        if (rows == 1)
            return new(SetOpeningBalanceStatus.Saved, book);
        if (book is null)
            return new(SetOpeningBalanceStatus.BookNotFound);
        if (book.OpeningBalanceOperationId == operationId)
            return book.OpeningAmountVnd == amountVnd && book.TrackingStartOn == startOn
                ? new(SetOpeningBalanceStatus.Replayed, book)
                : new(SetOpeningBalanceStatus.OperationConflict);
        return new(SetOpeningBalanceStatus.AlreadyConfigured);
    }
}
