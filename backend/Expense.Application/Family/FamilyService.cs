using Expense.Application.Auth;
using Expense.Domain;

namespace Expense.Application.Family;

// Dữ liệu nhận vào khi tạo sổ gia đình.
public sealed record FamilyBookInput(
    Guid? OperationId,
    string? Name);

// Dữ liệu nhận vào khi thêm thành viên.
public sealed record AddFamilyMemberInput(
    string? Email,
    string? Role);

// Dữ liệu nhận vào khi ghi một khoản Thu hoặc Chi.
public sealed record FamilyTransactionInput(
    Guid? OperationId,
    string? Kind,
    long? AmountVnd,
    DateOnly? OccurredOn,
    string? Note);

// Dữ liệu trả về khi liệt kê sổ.
public sealed record FamilyBookView(
    Guid Id,
    string Name,
    string Role);

// Dữ liệu trả về khi liệt kê thành viên.
public sealed record FamilyMemberView(
    Guid UserId,
    string DisplayName,
    string Role);

// Kết quả gồm dữ liệu và trạng thái gửi lại.
public sealed record FamilyResult<T>(
    T Item,
    bool Replayed);

public interface IFamilyRepository
{
    Task<FamilyBook?> FindBookAsync(
        Guid id,
        CancellationToken ct);

    Task<FamilyBook?> FindBookByOperationAsync(
        Guid ownerId,
        Guid operationId,
        CancellationToken ct);

    Task<IReadOnlyList<FamilyBookView>> ListBooksAsync(
        Guid userId,
        CancellationToken ct);

    Task<string?> FindMemberRoleAsync(
        Guid bookId,
        Guid userId,
        CancellationToken ct);

    Task<AppUser?> FindUserByEmailAsync(
        string normalizedEmail,
        CancellationToken ct);

    Task<IReadOnlyList<FamilyMemberView>> ListMembersAsync(
        Guid bookId,
        CancellationToken ct);

    Task<bool> TryAddBookAsync(
        FamilyBook book,
        CancellationToken ct);

    Task<bool> TryAddMemberAsync(
        FamilyMember member,
        CancellationToken ct);

    Task<FamilyTransaction?> FindTransactionAsync(
        Guid bookId,
        Guid operationId,
        CancellationToken ct);

    Task<IReadOnlyList<FamilyTransaction>> ListTransactionsAsync(
        Guid bookId,
        CancellationToken ct);

    Task<bool> TryAddTransactionAsync(
        FamilyTransaction transaction,
        CancellationToken ct);
}

public sealed class FamilyService(
    IFamilyRepository repository,
    TimeProvider clock)
{
    public async Task<FamilyResult<FamilyBook>> CreateBookAsync(
        Guid userId,
        FamilyBookInput input,
        CancellationToken ct)
    {
        if (
            input.OperationId is not { } operation ||
            operation == Guid.Empty
        )
        {
            throw new AppException(
                "operation_id_required",
                "Cần mã lần tạo.");
        }

        var name = input.Name?.Trim();

        if (
            string.IsNullOrWhiteSpace(name) ||
            name.Length > 80
        )
        {
            throw new AppException(
                "invalid_family_name",
                "Tên sổ cần từ 1 đến 80 ký tự.");
        }

        var previous =
            await repository.FindBookByOperationAsync(
                userId,
                operation,
                ct);

        if (previous is not null)
        {
            return ReplayBook(previous, name);
        }

        var book = new FamilyBook
        {
            OwnerId = userId,
            Name = name,
            OperationId = operation
        };

        if (await repository.TryAddBookAsync(book, ct))
        {
            return new(book, false);
        }

        previous =
            await repository.FindBookByOperationAsync(
                userId,
                operation,
                ct);

        if (previous is not null)
        {
            return ReplayBook(previous, name);
        }

        throw new AppException(
            "family_conflict",
            "Không thể tạo sổ. Hãy thử lại.",
            409);
    }

    public Task<IReadOnlyList<FamilyBookView>> ListBooksAsync(
        Guid userId,
        CancellationToken ct)
    {
        return repository.ListBooksAsync(userId, ct);
    }

    public async Task<string> RequireRoleAsync(
        Guid userId,
        Guid bookId,
        CancellationToken ct)
    {
        var book = await repository.FindBookAsync(
            bookId,
            ct);

        if (book is null)
        {
            throw HiddenBook();
        }

        if (book.OwnerId == userId)
        {
            return "Owner";
        }

        return await repository.FindMemberRoleAsync(
            bookId,
            userId,
            ct)
            ?? throw HiddenBook();
    }

    public async Task AddMemberAsync(
        Guid userId,
        Guid bookId,
        AddFamilyMemberInput input,
        CancellationToken ct)
    {
        var role = await RequireRoleAsync(
            userId,
            bookId,
            ct);

        if (role != "Owner")
        {
            throw new AppException(
                "owner_required",
                "Chỉ chủ sổ được thêm thành viên.",
                403);
        }

        var email = input.Email?.Trim();

        if (
            string.IsNullOrWhiteSpace(email) ||
            email.Length > 254
        )
        {
            throw new AppException(
                "invalid_email",
                "Cần email của tài khoản đã đăng ký.");
        }

        if (input.Role is not ("Editor" or "Viewer"))
        {
            throw new AppException(
                "invalid_family_role",
                "Quyền phải là Editor hoặc Viewer.");
        }

        var member =
            await repository.FindUserByEmailAsync(
                email.ToUpperInvariant(),
                ct)
            ?? throw new AppException(
                "user_not_found",
                "Không tìm thấy tài khoản.",
                404);

        if (member.Id == userId)
        {
            throw new AppException(
                "already_owner",
                "Bạn đã là chủ sổ.",
                409);
        }

        var added = await repository.TryAddMemberAsync(
            new FamilyMember
            {
                BookId = bookId,
                UserId = member.Id,
                Role = input.Role
            },
            ct);

        if (!added)
        {
            throw new AppException(
                "member_exists",
                "Tài khoản này đã là thành viên.",
                409);
        }
    }

    public async Task<IReadOnlyList<FamilyMemberView>> ListMembersAsync(
        Guid userId,
        Guid bookId,
        CancellationToken ct)
    {
        await RequireRoleAsync(userId, bookId, ct);

        return await repository.ListMembersAsync(
            bookId,
            ct);
    }

    public async Task<IReadOnlyList<FamilyTransaction>> ListTransactionsAsync(
        Guid userId,
        Guid bookId,
        CancellationToken ct)
    {
        await RequireRoleAsync(userId, bookId, ct);

        return await repository.ListTransactionsAsync(
            bookId,
            ct);
    }

    public async Task<FamilyResult<FamilyTransaction>> AddTransactionAsync(
        Guid userId,
        Guid bookId,
        FamilyTransactionInput input,
        CancellationToken ct)
    {
        var role = await RequireRoleAsync(
            userId,
            bookId,
            ct);

        if (role == "Viewer")
        {
            throw new AppException(
                "write_forbidden",
                "Bạn chỉ có quyền xem sổ.",
                403);
        }

        if (
            input.OperationId is not { } operation ||
            operation == Guid.Empty
        )
        {
            throw new AppException(
                "operation_id_required",
                "Cần mã lần ghi.");
        }

        var kind = input.Kind switch
        {
            "Income" => CategoryKind.Income,

            "Expense" => CategoryKind.Expense,

            _ => throw new AppException(
                "invalid_transaction_kind",
                "Loại phải là Income hoặc Expense.")
        };

        if (
            input.AmountVnd is not { } amount ||
            amount is < 1 or > 999_999_999
        )
        {
            throw new AppException(
                "invalid_amount",
                "Số tiền phải từ 1 đến 999.999.999đ.");
        }

        if (input.OccurredOn is not { } date)
        {
            throw new AppException(
                "date_required",
                "Cần ngày giao dịch.");
        }

        var today = DateOnly.FromDateTime(
            clock.GetUtcNow()
                .ToOffset(TimeSpan.FromHours(7))
                .Date);

        if (date > today)
        {
            throw new AppException(
                "future_date",
                "Không ghi ngày ở tương lai.");
        }

        var note = input.Note?.Trim() ?? "";

        if (note.Length > 500)
        {
            throw new AppException(
                "note_too_long",
                "Ghi chú tối đa 500 ký tự.");
        }

        var previous =
            await repository.FindTransactionAsync(
                bookId,
                operation,
                ct);

        if (previous is not null)
        {
            return ReplayTransaction(
                previous,
                userId,
                kind,
                amount,
                date,
                note);
        }

        var row = new FamilyTransaction
        {
            BookId = bookId,
            CreatedById = userId,
            OperationId = operation,
            Kind = kind,
            AmountVnd = amount,
            OccurredOn = date,
            Note = note
        };

        if (await repository.TryAddTransactionAsync(row, ct))
        {
            return new(row, false);
        }

        previous =
            await repository.FindTransactionAsync(
                bookId,
                operation,
                ct);

        if (previous is not null)
        {
            return ReplayTransaction(
                previous,
                userId,
                kind,
                amount,
                date,
                note);
        }

        throw new AppException(
            "family_conflict",
            "Không thể ghi giao dịch. Hãy thử lại.",
            409);
    }

    private static FamilyResult<FamilyBook> ReplayBook(
        FamilyBook book,
        string name)
    {
        if (book.Name == name)
        {
            return new(book, true);
        }

        throw new AppException(
            "operation_conflict",
            "Mã lần tạo đã dùng với tên khác.",
            409);
    }

    private static FamilyResult<FamilyTransaction> ReplayTransaction(
        FamilyTransaction row,
        Guid userId,
        CategoryKind kind,
        long amount,
        DateOnly date,
        string note)
    {
        if (
            row.CreatedById == userId &&
            row.Kind == kind &&
            row.AmountVnd == amount &&
            row.OccurredOn == date &&
            row.Note == note
        )
        {
            return new(row, true);
        }

        throw new AppException(
            "operation_conflict",
            "Mã lần ghi đã dùng với dữ liệu khác.",
            409);
    }

    private static AppException HiddenBook()
    {
        return new AppException(
            "family_not_found",
            "Không tìm thấy sổ gia đình.",
            404);
    }
}