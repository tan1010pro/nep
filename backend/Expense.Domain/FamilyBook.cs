namespace Expense.Domain;

public sealed class FamilyBook
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid OwnerId { get; set; }

    public required string Name { get; set; }

    public Guid OperationId { get; set; }
}

public sealed class FamilyMember
{
    public Guid BookId { get; set; }

    public Guid UserId { get; set; }

    // Owner được xác định bằng FamilyBook.OwnerId.
    // Bảng này chỉ lưu Editor hoặc Viewer.
    public required string Role { get; set; }
}

public sealed class FamilyTransaction
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid BookId { get; set; }

    public Guid CreatedById { get; set; }

    public Guid OperationId { get; set; }

    public CategoryKind Kind { get; set; }

    public long AmountVnd { get; set; }

    public DateOnly OccurredOn { get; set; }

    public required string Note { get; set; }
}