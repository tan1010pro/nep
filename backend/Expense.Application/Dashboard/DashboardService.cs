using Expense.Application.Auth;
using Expense.Domain;

namespace Expense.Application.Dashboard;

public sealed record DashboardData(Book Book, long Income, long Expense,
    long? CurrentBalanceVnd, int TransactionCount, IReadOnlyList<ExpenseTransaction> Transactions);

public interface IDashboardRepository
{
    Task<DashboardData?> GetAsync(Guid ownerId, CancellationToken ct);
}

public sealed class DashboardService(IDashboardRepository repository)
{
    public async Task<DashboardData> GetAsync(Guid ownerId, CancellationToken ct) =>
        await repository.GetAsync(ownerId, ct)
        ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
}
