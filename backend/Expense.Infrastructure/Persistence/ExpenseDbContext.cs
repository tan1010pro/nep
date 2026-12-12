using Expense.Domain;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class ExpenseDbContext(DbContextOptions<ExpenseDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<AppUser>().HasIndex(x => x.NormalizedEmail).IsUnique();
        model.Entity<AppUser>().Property(x => x.Email).HasMaxLength(254);
        model.Entity<AppUser>().Property(x => x.DisplayName).HasMaxLength(80);
        model.Entity<Book>().HasIndex(x => x.OwnerId).IsUnique();
        model.Entity<Book>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.OwnerId);
        model.Entity<UserSession>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.UserId);
        model.Entity<RefreshToken>().HasIndex(x => x.TokenHash).IsUnique();
        model.Entity<RefreshToken>().Property(x => x.ConsumedAt).IsConcurrencyToken();
        model.Entity<RefreshToken>().HasOne<UserSession>().WithMany().HasForeignKey(x => x.SessionId);
    }
}
