using Expense.Application.Auth;
using Expense.Domain;
using Microsoft.AspNetCore.Identity;

namespace Expense.Infrastructure.Auth;

public sealed class PasswordService : IPasswordService
{
    private readonly PasswordHasher<AppUser> hasher = new();
    public string Hash(AppUser user, string password) => hasher.HashPassword(user, password);
    public bool Verify(AppUser user, string password) =>
        !string.IsNullOrEmpty(user.PasswordHash) &&
        hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
}
