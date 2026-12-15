using Expense.Application.Auth;
using Expense.Domain;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class AuthRepository(ExpenseDbContext db) : IAuthRepository
{
    public Task<AppUser?> FindByEmailAsync(string email, CancellationToken ct) => db.Users.SingleOrDefaultAsync(x => x.NormalizedEmail == email, ct);
    public Task<AppUser?> FindUserAsync(Guid id, CancellationToken ct) => db.Users.SingleOrDefaultAsync(x => x.Id == id, ct);
    public Task<RefreshToken?> FindRefreshAsync(string hash, CancellationToken ct) => db.RefreshTokens.SingleOrDefaultAsync(x => x.TokenHash == hash, ct);
    public Task<UserSession?> FindSessionAsync(Guid id, CancellationToken ct) => db.Sessions.SingleOrDefaultAsync(x => x.Id == id, ct);
    public void AddUserWithBook(AppUser user)
    {
        var book = new Book { OwnerId = user.Id };
        db.Users.Add(user);
        db.Books.Add(book);
        db.Categories.AddRange(
            new Category { BookId = book.Id, Kind = CategoryKind.Income, Name = "Khác", NormalizedName = "KHÁC" },
            new Category { BookId = book.Id, Kind = CategoryKind.Expense, Name = "Khác", NormalizedName = "KHÁC" });
    }
    public void AddSession(UserSession session, RefreshToken refresh) { db.Sessions.Add(session); db.RefreshTokens.Add(refresh); }
    public void AddRefresh(RefreshToken token) => db.RefreshTokens.Add(token);
    public async Task SaveAsync(CancellationToken ct)
    {
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { throw new AppException("session_conflict", "Phiên đã thay đổi. Vui lòng đăng nhập lại.", 401); }
        catch (DbUpdateException ex) when (ex.InnerException is SqliteException { SqliteErrorCode: 19 })
        { throw new AppException("conflict", "Dữ liệu đã tồn tại hoặc vừa được thay đổi.", 409); }
    }
}
