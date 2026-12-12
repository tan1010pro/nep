using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Expense.Application.Auth;
using Expense.Domain;
using Microsoft.IdentityModel.Tokens;

namespace Expense.Infrastructure.Auth;

public sealed record JwtSettings(string Key, string Issuer, string Audience);

public sealed class JwtTokenService(JwtSettings settings, TimeProvider clock) : ITokenService
{
    public AccessToken CreateAccessToken(AppUser user, Guid sessionId)
    {
        var now = clock.GetUtcNow();
        var expires = now.AddMinutes(15);
        var token = new JwtSecurityToken(settings.Issuer, settings.Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()), new Claim("sid", sessionId.ToString()), new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())],
            now.UtcDateTime, expires.UtcDateTime,
            new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Key)), SecurityAlgorithms.HmacSha256));
        return new AccessToken(new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
    public string GenerateRefreshToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(64));
    public string HashRefreshToken(string rawToken) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));
}
