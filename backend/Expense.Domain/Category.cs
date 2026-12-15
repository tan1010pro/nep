namespace Expense.Domain;

public enum CategoryKind
{
    Income = 1,  // Thu
    Expense = 2  // Chi
}

public sealed class Category
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get; set; }
    public CategoryKind Kind { get; set; }
    public required string Name { get; set; }
    public required string NormalizedName { get; set; }
    public DateTimeOffset? ArchivedAt { get; set; }
    public Guid? CreateOperationId { get; set; }
}