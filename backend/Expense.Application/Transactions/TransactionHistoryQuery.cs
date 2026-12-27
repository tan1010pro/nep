using Expense.Domain;

namespace Expense.Application.Transactions;

public sealed record TransactionHistoryQuery(
    DateOnly? From,
    DateOnly? To,
    CategoryKind? Kind,
    Guid? CategoryId,
    int Page = 1,
    int PageSize = 20);

public sealed record TransactionHistoryPage(
    IReadOnlyList<ExpenseTransaction> Items,
    int Page,
    int PageSize,
    bool HasMore);
