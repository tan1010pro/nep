using Expense.Domain;

namespace Expense.Application.Auth;

public sealed record UserProfile(Guid Id, string Email, string DisplayName);
public sealed record AuthResult(string AccessToken, DateTimeOffset ExpiresAt, UserProfile User, string RefreshToken);
public sealed record AccessToken(string Value, DateTimeOffset ExpiresAt);
public sealed record RegisterInput(string Email, string Password, string DisplayName);
public sealed record LoginInput(string Email, string Password);

public sealed class AppException(string code, string message, int status = 400) : Exception(message)
{
    public string Code { get; } = code;
    public int Status { get; } = status;
}

public interface IAuthRepository
{
    Task<AppUser?> FindByEmailAsync(string normalizedEmail, CancellationToken ct);
    Task<AppUser?> FindUserAsync(Guid id, CancellationToken ct);
    Task<RefreshToken?> FindRefreshAsync(string hash, CancellationToken ct);
    Task<UserSession?> FindSessionAsync(Guid id, CancellationToken ct);
    void AddUserWithBook(AppUser user);
    void AddSession(UserSession session, RefreshToken refresh);
    void AddRefresh(RefreshToken token);
    Task SaveAsync(CancellationToken ct);
}

public interface IPasswordService
{
    string Hash(AppUser user, string password);
    bool Verify(AppUser user, string password);
}

public interface ITokenService
{
    AccessToken CreateAccessToken(AppUser user, Guid sessionId);
    string GenerateRefreshToken();
    string HashRefreshToken(string rawToken);
}
