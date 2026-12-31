using System.Net.Mail;
using Expense.Domain;

namespace Expense.Application.Auth;

public sealed class AuthService(IAuthRepository repository, IPasswordService passwords, ITokenService tokens, TimeProvider clock)
{
    public async Task<UserProfile> GetProfileAsync(Guid userId, CancellationToken ct) =>
        Profile(await repository.FindUserAsync(userId, ct) ?? throw Unauthorized());

    public async Task<bool> IsSessionValidAsync(Guid sessionId, Guid userId, CancellationToken ct)
    {
        var session = await repository.FindSessionAsync(sessionId, ct);
        return session is not null && session.UserId == userId &&
            session.RevokedAt is null && session.ExpiresAt > clock.GetUtcNow();
    }
    public async Task<AuthResult> RegisterAsync(RegisterInput input, CancellationToken ct)
    {
        var email = input.Email.Trim();
        var name = input.DisplayName.Trim();
        if (email.Length > 254 || !MailAddress.TryCreate(email, out var parsed) || parsed.Address != email)
            throw new AppException("invalid_email", "Email không hợp lệ.");
        if (name.Length is < 2 or > 80)
            throw new AppException("invalid_name", "Tên hiển thị phải có 2–80 ký tự.");
        if (input.Password.Length is < 12 or > 128)
            throw new AppException("invalid_password", "Mật khẩu cần có 12–128 ký tự.");
        if (await repository.FindByEmailAsync(email.ToUpperInvariant(), ct) is not null)
            throw new AppException("email_exists", "Email đã được đăng ký.", 409);
        var user = new AppUser { Email = email, NormalizedEmail = email.ToUpperInvariant(), DisplayName = name };
        user.PasswordHash = passwords.Hash(user, input.Password);
        repository.AddUserWithBook(user);
        return await IssueAsync(user, ct);
    }

    public async Task<AuthResult> LoginAsync(LoginInput input, CancellationToken ct)
    {
        var user = await repository.FindByEmailAsync(input.Email.Trim().ToUpperInvariant(), ct);
        var candidate = user ?? DummyUser;
        if (!passwords.Verify(candidate, input.Password) || user is null)
            throw Unauthorized("Email hoặc mật khẩu chưa đúng.");
        return await IssueAsync(user, ct);
    }

    private static readonly AppUser DummyUser = new() { Email = "invalid@local.test", NormalizedEmail = "INVALID@LOCAL.TEST", DisplayName = "Invalid", PasswordHash = "" };

    public async Task<AuthResult> RefreshAsync(string rawToken, CancellationToken ct)
    {
        var refresh = await repository.FindRefreshAsync(tokens.HashRefreshToken(rawToken), ct);
        var now = clock.GetUtcNow();
        if (refresh is null) throw Unauthorized();
        var session = await repository.FindSessionAsync(refresh.SessionId, ct);
        if (session is null || session.RevokedAt is not null || session.ExpiresAt <= now) throw Unauthorized();
        if (refresh.ConsumedAt is not null)
        {
            session.RevokedAt = now;
            await repository.SaveAsync(ct);
            throw Unauthorized("Phiên đã được thu hồi. Vui lòng đăng nhập lại.");
        }
        if (refresh.ExpiresAt <= now) throw Unauthorized();
        var user = await repository.FindUserAsync(session.UserId, ct) ?? throw Unauthorized();
        refresh.ConsumedAt = now;
        var nextRaw = tokens.GenerateRefreshToken();
        repository.AddRefresh(new RefreshToken { SessionId = session.Id, TokenHash = tokens.HashRefreshToken(nextRaw), ExpiresAt = session.ExpiresAt });
        await repository.SaveAsync(ct);
        var access = tokens.CreateAccessToken(user, session.Id);
        return new AuthResult(access.Value, access.ExpiresAt, Profile(user), nextRaw);
    }

    public async Task LogoutAsync(string? rawToken, Guid? authenticatedSession, CancellationToken ct)
    {
        if (authenticatedSession is { } sid)
        {
            var active = await repository.FindSessionAsync(sid, ct);
            if (active is not null) active.RevokedAt = clock.GetUtcNow();
        }
        if (!string.IsNullOrWhiteSpace(rawToken))
        {
            var refresh = await repository.FindRefreshAsync(tokens.HashRefreshToken(rawToken), ct);
            if (refresh is not null)
            {
                var session = await repository.FindSessionAsync(refresh.SessionId, ct);
                if (session is not null) session.RevokedAt = clock.GetUtcNow();
            }
        }
        await repository.SaveAsync(ct);
    }

    private async Task<AuthResult> IssueAsync(AppUser user, CancellationToken ct)
    {
        var session = new UserSession { UserId = user.Id, CreatedAt = clock.GetUtcNow(), ExpiresAt = clock.GetUtcNow().AddDays(7) };
        var raw = tokens.GenerateRefreshToken();
        repository.AddSession(session, new RefreshToken { SessionId = session.Id, TokenHash = tokens.HashRefreshToken(raw), ExpiresAt = session.ExpiresAt });
        await repository.SaveAsync(ct);
        var access = tokens.CreateAccessToken(user, session.Id);
        return new AuthResult(access.Value, access.ExpiresAt, Profile(user), raw);
    }

    public static UserProfile Profile(AppUser user) => new(user.Id, user.Email, user.DisplayName);
    private static AppException Unauthorized(string message = "Phiên đăng nhập hết hạn. Vui lòng đăng nhập lại.") => new("unauthorized", message, 401);
}
