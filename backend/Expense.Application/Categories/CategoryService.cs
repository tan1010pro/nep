using System.Text;
using Expense.Application.Auth;
using Expense.Domain;

namespace Expense.Application.Categories;

public sealed record CreateCategoryInput(Guid? OperationId, string? Kind, string? Name);
public sealed record CreateCategoryResult(Category Category, bool Replayed);

public interface ICategoryRepository
{
    Task<Book?> FindOwnedBookAsync(Guid ownerId, CancellationToken ct);
    Task<Category?> FindByOperationAsync(Guid bookId, Guid operationId, CancellationToken ct);
    Task<Category?> FindByIdAsync(Guid bookId, Guid id, CancellationToken ct);
    Task<Category?> FindActiveByNameAsync(Guid bookId, CategoryKind kind, string normalizedName, CancellationToken ct);
    Task<IReadOnlyList<Category>> ListActiveAsync(Guid bookId, CategoryKind? kind, CancellationToken ct);
    Task<bool> TryAddAsync(Category category, CancellationToken ct);
}

public sealed class CategoryService(ICategoryRepository repository)
{
    public async Task<CreateCategoryResult> CreateAsync(Guid ownerId, CreateCategoryInput input, CancellationToken ct)
    {
        if (input.OperationId is not { } operationId || operationId == Guid.Empty)
            throw new AppException("operation_id_required", "Cần mã lần tạo.");
        var kind = ParseKind(input.Kind);
        var name = input.Name?.Trim().Normalize(NormalizationForm.FormC);
        if (string.IsNullOrWhiteSpace(name) || name.Length > 50)
            throw new AppException("invalid_category_name", "Tên danh mục cần có 1–50 ký tự.");
        var normalizedName = name.ToUpperInvariant();
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);

        var prior = await repository.FindByOperationAsync(book.Id, operationId, ct);
        if (prior is not null) return ResolveReplay(prior, kind, name);
        if (await repository.FindActiveByNameAsync(book.Id, kind, normalizedName, ct) is not null)
            throw new AppException("category_name_exists", "Tên danh mục đã có trong sổ và loại này.", 409);

        var category = new Category
        {
            BookId = book.Id, Kind = kind, Name = name,
            NormalizedName = normalizedName, CreateOperationId = operationId
        };
        if (await repository.TryAddAsync(category, ct)) return new(category, false);

        // Another request may have inserted the same operation or name after our read.
        prior = await repository.FindByOperationAsync(book.Id, operationId, ct);
        if (prior is not null) return ResolveReplay(prior, kind, name);
        if (await repository.FindActiveByNameAsync(book.Id, kind, normalizedName, ct) is not null)
            throw new AppException("category_name_exists", "Tên danh mục đã có trong sổ và loại này.", 409);
        throw new AppException("category_conflict", "Danh mục vừa thay đổi. Hãy tải lại.", 409);
    }

    public async Task<IReadOnlyList<Category>> ListAsync(Guid ownerId, string? kindText, CancellationToken ct)
    {
        CategoryKind? kind = string.IsNullOrWhiteSpace(kindText) ? null : ParseKind(kindText);
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
        return await repository.ListActiveAsync(book.Id, kind, ct);
    }

    public async Task<Category> GetAsync(Guid ownerId, Guid id, CancellationToken ct)
    {
        var book = await repository.FindOwnedBookAsync(ownerId, ct)
            ?? throw new AppException("book_not_found", "Không tìm thấy sổ cá nhân.", 404);
        return await repository.FindByIdAsync(book.Id, id, ct)
            ?? throw new AppException("category_not_found", "Không tìm thấy danh mục.", 404);
    }

    private static CreateCategoryResult ResolveReplay(Category prior, CategoryKind kind, string name)
    {
        if (prior.Kind != kind || prior.Name != name)
            throw new AppException("operation_conflict", "Mã lần tạo đã dùng với dữ liệu khác.", 409);
        return new(prior, true);
    }

    private static CategoryKind ParseKind(string? value)
    {
        if (string.Equals(value, "Income", StringComparison.OrdinalIgnoreCase)) return CategoryKind.Income;
        if (string.Equals(value, "Expense", StringComparison.OrdinalIgnoreCase)) return CategoryKind.Expense;
        throw new AppException("invalid_category_kind", "Loại danh mục phải là Income hoặc Expense.");
    }
}
