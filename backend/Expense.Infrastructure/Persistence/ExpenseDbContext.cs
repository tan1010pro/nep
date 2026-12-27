using Expense.Domain;
using Microsoft.EntityFrameworkCore;

namespace Expense.Infrastructure.Persistence;

public sealed class ExpenseDbContext(DbContextOptions<ExpenseDbContext> options) : DbContext(options)
{   
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Book> Books => Set<Book>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ExpenseTransaction> Transactions => Set<ExpenseTransaction>();
    public DbSet<FamilyBook> FamilyBooks => Set<FamilyBook>();

    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();

    public DbSet<FamilyTransaction> FamilyTransactions => Set<FamilyTransaction>();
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
        model.Entity<Category>().HasOne<Book>().WithMany().HasForeignKey(x => x.BookId);
        model.Entity<Category>()
            .HasIndex(x => new { x.BookId, x.Kind, x.NormalizedName })
            .IsUnique()
            .HasFilter("\"ArchivedAt\" IS NULL");
        model.Entity<Category>()
            .HasIndex(x => new { x.BookId, x.CreateOperationId })
            .IsUnique()
            .HasFilter("\"CreateOperationId\" IS NOT NULL");
        model.Entity<Category>().Property(x => x.Name).HasMaxLength(50);
        model.Entity<Category>().Property(x => x.NormalizedName).HasMaxLength(50);
        model.Entity<Category>().HasAlternateKey(x => new { x.BookId, x.Id, x.Kind });
        model.Entity<ExpenseTransaction>().HasOne<Book>().WithMany().HasForeignKey(x => x.BookId);
        model.Entity<ExpenseTransaction>().HasOne<AppUser>().WithMany().HasForeignKey(x => x.CreatedById);
        model.Entity<ExpenseTransaction>().HasOne<Category>().WithMany()
            .HasForeignKey(x => new { x.BookId, x.CategoryId, x.Kind })
            .HasPrincipalKey(x => new { x.BookId, x.Id, x.Kind });
        model.Entity<ExpenseTransaction>().HasIndex(x => new { x.BookId, x.OperationId }).IsUnique();
        model.Entity<ExpenseTransaction>().HasIndex(x => new { x.BookId, x.OccurredOn, x.Id });
        model.Entity<ExpenseTransaction>().Property(x => x.Note).HasMaxLength(500);
        model.Entity<FamilyBook>()
            .Property(x => x.Name)
            .HasMaxLength(80);

        model.Entity<FamilyBook>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.OwnerId);

        model.Entity<FamilyBook>()
            .HasIndex(x => new
            {
                x.OwnerId,
                x.OperationId
            })
            .IsUnique();

        model.Entity<FamilyMember>()
            .HasKey(x => new
            {
                x.BookId,
                x.UserId
            });

        model.Entity<FamilyMember>()
            .Property(x => x.Role)
            .HasMaxLength(6);

        model.Entity<FamilyMember>()
            .ToTable(t =>
                t.HasCheckConstraint(
                    "CK_FamilyMember_Role",
                    "\"Role\" IN ('Editor', 'Viewer')"));

        model.Entity<FamilyMember>()
            .HasOne<FamilyBook>()
            .WithMany()
            .HasForeignKey(x => x.BookId);

        model.Entity<FamilyMember>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.UserId);

        model.Entity<FamilyTransaction>()
            .Property(x => x.Note)
            .HasMaxLength(500);

        model.Entity<FamilyTransaction>()
            .HasOne<FamilyBook>()
            .WithMany()
            .HasForeignKey(x => x.BookId);

        model.Entity<FamilyTransaction>()
            .HasOne<AppUser>()
            .WithMany()
            .HasForeignKey(x => x.CreatedById);

        model.Entity<FamilyTransaction>()
            .HasIndex(x => new
            {
                x.BookId,
                x.OperationId
            })
            .IsUnique();

        model.Entity<FamilyTransaction>()
            .HasIndex(x => new
            {
                x.BookId,
                x.OccurredOn,
                x.Id
            });
    }
}
