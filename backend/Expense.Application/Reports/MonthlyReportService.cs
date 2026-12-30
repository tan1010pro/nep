using Expense.Application.Auth;

using Expense.Domain;

 

namespace Expense.Application.Reports;

 

public sealed record ReportRow(CategoryKind Kind, long AmountVnd);

public sealed record MonthlyReport(int Year, int Month, long IncomeVnd,

    long ExpenseVnd, long DifferenceVnd, int TransactionCount);

 

public interface IMonthlyReportRepository

{

    Task<Guid?> FindOwnedBookIdAsync(Guid ownerId, CancellationToken ct);

    Task<IReadOnlyList<ReportRow>> ListAsync(Guid bookId, DateOnly from,

        DateOnly until, CancellationToken ct);

}

 

public interface IReportAdvice

{

    Task<string> GetAdviceAsync(MonthlyReport report, CancellationToken ct);

}

 

public sealed class MonthlyReportService(IMonthlyReportRepository repository,

    IReportAdvice advice)

{

    public async Task<MonthlyReport> GetAsync(Guid ownerId, int year, int month,

        CancellationToken ct)

    {

        if (year < 1 || year > 9998 || month < 1 || month > 12)

            throw new AppException("invalid_month", "Năm hoặc tháng không hợp lệ.");

        var bookId = await repository.FindOwnedBookIdAsync(ownerId, ct)

            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);

        var from = new DateOnly(year, month, 1);

        var rows = await repository.ListAsync(bookId, from, from.AddMonths(1), ct);

        var income = rows.Where(x => x.Kind == CategoryKind.Income).Sum(x => x.AmountVnd);

        var expense = rows.Where(x => x.Kind == CategoryKind.Expense).Sum(x => x.AmountVnd);

        return new MonthlyReport(year, month, income, expense, checked(income - expense), rows.Count);

    }

 

    public async Task<string> GetAdviceAsync(Guid ownerId, int year, int month,

        CancellationToken ct)

    {

        var report = await GetAsync(ownerId, year, month, ct);

        if (report.TransactionCount == 0)

            throw new AppException("no_transactions", "Tháng này chưa có giao dịch để phân tích.");

        return await advice.GetAdviceAsync(report, ct);

    }

}