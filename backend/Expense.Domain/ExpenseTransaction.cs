namespace Expense.Domain;

public sealed class ExpenseTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid BookId { get; set; }
    public Guid CategoryId { get; set; }
    public Guid CreatedById { get; set; }
    public CategoryKind Kind { get; set; }
    public long AmountVnd { get; set; }
    public DateOnly OccurredOn { get; set; }
    public string Note { get; set; } = "";
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? DeletedAt { get; set; }
    public Guid OperationId { get; set; }
    public long Version { get; set; } = 1;
}
