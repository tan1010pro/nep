using Expense.Domain;
using Expense.Application.Auth;

namespace Expense.Application.Books;

public sealed record SetOpeningBalanceInput(
    Guid? OperationId,
    long? OpeningAmountVnd,
    DateOnly? TrackingStartOn);
public sealed record EditOpeningBalanceInput(long? ExpectedAmount, DateOnly? ExpectedStartOn, long? Amount, DateOnly? StartOn);
public enum SetOpeningBalanceStatus { Saved, Replayed, MissingOperationId, MissingAmount, NegativeAmount, MissingDate, FutureDate, BookNotFound, AlreadyConfigured, OperationConflict }
public sealed record SetOpeningBalanceResult(SetOpeningBalanceStatus Status, Book? Book = null);

public interface IOpeningBalanceRepository
{
    Task<int> TrySetAsync(Guid ownerId, Guid operationId, long amountVnd, DateOnly startOn, CancellationToken ct);
    Task<int> TryEditAsync(Guid ownerId, long expectedAmount, DateOnly expectedStart, long amount, DateOnly start, CancellationToken ct);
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
    public async Task<Book> EditAsync(
        Guid ownerId,
        EditOpeningBalanceInput input,
        CancellationToken ct)
    {
        if (
            input.ExpectedAmount is null ||
            input.ExpectedStartOn is null
        )
        {
            throw new AppException(
                "expected_balance_required",
                "Cần số dư và ngày mốc hiện đang hiển thị.");
        }

        if (input.Amount is null || input.Amount < 0)
        {
            throw new AppException(
                "invalid_opening_amount",
                "Số dư đầu kỳ phải là số nguyên không âm.");
        }

        if (input.StartOn is null)
        {
            throw new AppException(
                "tracking_start_required",
                "Cần ngày bắt đầu theo dõi.");
        }

        var today = DateOnly.FromDateTime(
            clock.GetUtcNow()
                .ToOffset(TimeSpan.FromHours(7))
                .Date);

        if (input.StartOn > today)
        {
            throw new AppException(
                "tracking_start_future",
                "Ngày bắt đầu không được ở tương lai.");
        }

        var book = await repository.FindByOwnerAsync(
                       ownerId,
                       ct)
                   ?? throw new AppException(
                       "book_not_found",
                       "Không tìm thấy sổ cá nhân.",
                       404);

        if (
            book.OpeningAmountVnd is null ||
            book.TrackingStartOn is null
        )
        {
            throw new AppException(
                "opening_balance_missing",
                "Hãy thiết lập số dư ban đầu trước.",
                409);
        }

        var updatedRows = await repository.TryEditAsync(
            ownerId,
            input.ExpectedAmount.Value,
            input.ExpectedStartOn.Value,
            input.Amount.Value,
            input.StartOn.Value,
            ct);

        if (updatedRows != 1)
        {
            throw new AppException(
                "balance_conflict",
                "Mốc số dư đã thay đổi. Hãy tải lại.",
                409);
        }

        book.OpeningAmountVnd = input.Amount;
        book.TrackingStartOn = input.StartOn;

        return book;
    }
}
