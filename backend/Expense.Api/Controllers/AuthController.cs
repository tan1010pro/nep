using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Expense.Application.Auth;
using Expense.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Expense.Api.Controllers;

[ApiController, Route("api/auth")]
public sealed class AuthController(AuthService auth, ExpenseDbContext db, IWebHostEnvironment environment, IConfiguration configuration) : ControllerBase
{
    private const string CookieName = "expense_refresh";
    public sealed record LoginRequest([Required, EmailAddress, MaxLength(254)] string Email, [Required, MaxLength(128)] string Password);
    public sealed record RegisterRequest([Required, EmailAddress, MaxLength(254)] string Email, [Required, MinLength(12), MaxLength(128)] string Password, [Required, MinLength(2), MaxLength(80)] string DisplayName);

    [HttpPost("register"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Register(RegisterRequest request, CancellationToken ct) => SessionResponse(await auth.RegisterAsync(new(request.Email, request.Password, request.DisplayName), ct));

    [HttpPost("login"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Login(LoginRequest request, CancellationToken ct) => SessionResponse(await auth.LoginAsync(new(request.Email, request.Password), ct));

    [HttpPost("refresh"), EnableRateLimiting("auth")]
    public async Task<IActionResult> Refresh(CancellationToken ct)
    {
        CheckSessionRequest();
        var raw = Request.Cookies[CookieName];
        if (string.IsNullOrWhiteSpace(raw)) return Unauthorized();
        try { return SessionResponse(await auth.RefreshAsync(raw, ct)); }
        catch (AppException ex) when (ex.Status == 401) { Response.Cookies.Delete(CookieName, CookieOptions()); throw; }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        CheckSessionRequest();
        Guid? sid = Guid.TryParse(User.FindFirstValue("sid"), out var id) ? id : null;
        await auth.LogoutAsync(Request.Cookies[CookieName], sid, ct);
        Response.Cookies.Delete(CookieName, CookieOptions());
        return NoContent();
    }

    [Authorize, HttpGet("me")]
    public async Task<IActionResult> Me(CancellationToken ct)
    {
        var uid = Guid.Parse(User.FindFirstValue("sub")!);
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == uid, ct);
        return Ok(AuthService.Profile(user));
    }

    private IActionResult SessionResponse(AuthResult result)
    {
        Response.Cookies.Append(CookieName, result.RefreshToken, CookieOptions(DateTimeOffset.UtcNow.AddDays(7)));
        return Ok(new { result.AccessToken, result.ExpiresAt, result.User });
    }
    private CookieOptions CookieOptions(DateTimeOffset? expiry = null) => new()
    {
        HttpOnly = true, Secure = !environment.IsDevelopment(), SameSite = SameSiteMode.Strict,
        Path = "/api/auth", Expires = expiry, IsEssential = true
    };
    private void CheckSessionRequest()
    {
        var origin = Request.Headers.Origin.ToString();
        var allowed = configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];
        if (Request.Headers["X-Session-Request"] != "1" || (!string.IsNullOrEmpty(origin) && !allowed.Contains(origin, StringComparer.OrdinalIgnoreCase)))
            throw new AppException("forbidden", "Yêu cầu phiên đăng nhập không hợp lệ.", 403);
    }
}
