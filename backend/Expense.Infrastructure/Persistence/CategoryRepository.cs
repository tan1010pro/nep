using Expense.Application.Categories;
using Expense.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class CategoryRepository(ExpenseDbContext db) : ICategoryRepository
{
    public Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct) =>
        db.Books.AsNoTracking().SingleOrDefaultAsync(x => x.OwnerId == ownerId, ct);

    public Task<Category?> FindByOperationAsync(Guid bookId, Guid operationId, CancellationToken ct) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.CreateOperationId == operationId, ct);

    public Task<Category?> FindByIdAsync(Guid bookId, Guid id, CancellationToken ct) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.Id == id && x.ArchivedAt == null, ct);

    public Task<Category?> FindActiveByNameAsync(Guid bookId, CategoryKind kind, string normalizedName, CancellationToken ct) =>
        db.Categories.AsNoTracking().SingleOrDefaultAsync(x => x.BookId == bookId && x.Kind == kind &&
            x.NormalizedName == normalizedName && x.ArchivedAt == null, ct);

    public async Task<IReadOnlyList<Category>> ListActiveAsync(Guid bookId, CategoryKind? kind, CancellationToken ct)
    {
        var query = db.Categories.AsNoTracking().Where(x => x.BookId == bookId && x.ArchivedAt == null);
        if (kind is not null) query = query.Where(x => x.Kind == kind);
        return await query.OrderBy(x => x.Kind).ThenBy(x => x.Name).ToListAsync(ct);
    }
    public async Task<IReadOnlyList<Category>> ListAllAsync(
        Guid bookId,
        CancellationToken ct)
    {
        return await db.Categories
            .AsNoTracking()
            .Where(x => x.BookId == bookId)
            .OrderBy(x => x.Kind)
            .ThenBy(x => x.Name)
            .ToListAsync(ct);
    }

    public async Task<int> TryRenameAsync(
        Guid bookId,
        Guid id,
        string expectedName,
        string name,
        string normalizedName,
        CancellationToken ct)
    {
        try
        {
            return await db.Categories
                .Where(x =>
                    x.BookId == bookId &&
                    x.Id == id &&
                    x.ArchivedAt == null &&
                    x.Name == expectedName)
                .ExecuteUpdateAsync(
                    set => set
                        .SetProperty(
                            x => x.Name,
                            name)
                        .SetProperty(
                            x => x.NormalizedName,
                            normalizedName),
                    ct);
        }
        catch (SqliteException ex)
            when (
                ex.SqliteErrorCode == 19 &&
                ex.SqliteExtendedErrorCode == 2067
            )
        {
            throw new CategoryNameConflictException();
        }
    }

    public Task<int> TryArchiveAsync(
        Guid bookId,
        Guid id,
        string expectedName,
        DateTimeOffset now,
        CancellationToken ct)
    {
        return db.Categories
            .Where(x =>
                x.BookId == bookId &&
                x.Id == id &&
                x.ArchivedAt == null &&
                x.Name == expectedName)
            .ExecuteUpdateAsync(
                set => set.SetProperty(
                    x => x.ArchivedAt,
                    now),
                ct);
    }
    public async Task<bool> TryAddAsync(Category category, CancellationToken ct)
    {
        db.Categories.Add(category);
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        {
            db.Entry(category).State = EntityState.Detached;
            return false;
        }
    }
}
