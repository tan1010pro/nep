using Expense.Application.Family;
using Expense.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class FamilyRepository(
    ExpenseDbContext db) : IFamilyRepository
{
    public Task<FamilyBook?> FindBookAsync(
        Guid id,
        CancellationToken ct)
    {
        return db.FamilyBooks
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.Id == id,
                ct);
    }

    public Task<FamilyBook?> FindBookByOperationAsync(
        Guid ownerId,
        Guid operationId,
        CancellationToken ct)
    {
        return db.FamilyBooks
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.OwnerId == ownerId &&
                    x.OperationId == operationId,
                ct);
    }
    public async Task<IReadOnlyList<FamilyBookView>> ListBooksAsync(
        Guid userId,
        CancellationToken ct)
    {
        var owned = await db.FamilyBooks
            .AsNoTracking()
            .Where(x => x.OwnerId == userId)
            .Select(x => new FamilyBookView(
                x.Id,
                x.Name,
                "Owner"))
            .ToListAsync(ct);

        var joined = await (
            from member in db.FamilyMembers.AsNoTracking()
            join book in db.FamilyBooks.AsNoTracking()
                on member.BookId equals book.Id
            where member.UserId == userId
            select new FamilyBookView(
                book.Id,
                book.Name,
                member.Role)
        ).ToListAsync(ct);

        return owned
            .Concat(joined)
            .OrderBy(x => x.Name)
            .ThenBy(x => x.Id)
            .ToArray();
    }
    public Task<string?> FindMemberRoleAsync(
        Guid bookId,
        Guid userId,
        CancellationToken ct)
    {
        return db.FamilyMembers
            .AsNoTracking()
            .Where(x =>
                x.BookId == bookId &&
                x.UserId == userId)
            .Select(x => x.Role)
            .SingleOrDefaultAsync(ct);
    }

    public Task<AppUser?> FindUserByEmailAsync(
        string normalizedEmail,
        CancellationToken ct)
    {
        return db.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x => x.NormalizedEmail == normalizedEmail,
                ct);
    }
    public async Task<IReadOnlyList<FamilyMemberView>> ListMembersAsync(
        Guid bookId,
        CancellationToken ct)
    {
        var owner = await (
            from book in db.FamilyBooks.AsNoTracking()
            join user in db.Users.AsNoTracking()
                on book.OwnerId equals user.Id
            where book.Id == bookId
            select new FamilyMemberView(
                user.Id,
                user.DisplayName,
                "Owner")
        ).SingleAsync(ct);

        var members = await (
            from member in db.FamilyMembers.AsNoTracking()
            join user in db.Users.AsNoTracking()
                on member.UserId equals user.Id
            where member.BookId == bookId
            select new FamilyMemberView(
                user.Id,
                user.DisplayName,
                member.Role)
        ).ToListAsync(ct);

        return new[] { owner }
            .Concat(members)
            .ToArray();
    }
    public async Task<bool> TryAddBookAsync(
        FamilyBook book,
        CancellationToken ct)
    {
        db.FamilyBooks.Add(book);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
            when (UniqueConflict(ex))
        {
            db.Entry(book).State =
                EntityState.Detached;

            return false;
        }
    }
    public async Task<bool> TryAddMemberAsync(
        FamilyMember member,
        CancellationToken ct)
    {
        db.FamilyMembers.Add(member);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
            when (UniqueConflict(ex))
        {
            db.Entry(member).State =
                EntityState.Detached;

            return false;
        }
    }
    public Task<FamilyTransaction?> FindTransactionAsync(
        Guid bookId,
        Guid operationId,
        CancellationToken ct)
    {
        return db.FamilyTransactions
            .AsNoTracking()
            .SingleOrDefaultAsync(
                x =>
                    x.BookId == bookId &&
                    x.OperationId == operationId,
                ct);
    }

    public async Task<IReadOnlyList<FamilyTransaction>> ListTransactionsAsync(
        Guid bookId,
        CancellationToken ct)
    {
        return await db.FamilyTransactions
            .AsNoTracking()
            .Where(x => x.BookId == bookId)
            .OrderByDescending(x => x.OccurredOn)
            .ThenByDescending(x => x.Id)
            .Take(50)
            .ToListAsync(ct);
    }

    public async Task<bool> TryAddTransactionAsync(
        FamilyTransaction transaction,
        CancellationToken ct)
    {
        db.FamilyTransactions.Add(transaction);

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
            when (UniqueConflict(ex))
        {
            db.Entry(transaction).State =
                EntityState.Detached;

            return false;
        }
    }

    private static bool UniqueConflict(DbUpdateException ex)
    {
        return ex.InnerException is SqliteException
        {
            SqliteExtendedErrorCode: 2067 or 1555
        };
    }
}
