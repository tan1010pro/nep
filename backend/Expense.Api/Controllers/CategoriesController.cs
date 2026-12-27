using System.Security.Claims;
using Expense.Application.Categories;
using Expense.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/books/me/categories")]
public sealed class CategoriesController(CategoryService categories) : ControllerBase
{
    public sealed record CreateCategoryRequest(Guid? OperationId, string? Kind, string? Name);

    [HttpPost]
    public async Task<IActionResult> Create(CreateCategoryRequest request, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var result = await categories.CreateAsync(ownerId,
            new(request.OperationId, request.Kind, request.Name), ct);
        var response = View(result.Category, result.Replayed);
        return result.Replayed ? Ok(response) : Created($"/api/books/me/categories/{result.Category.Id}", response);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? kind, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        var rows = await categories.ListAsync(ownerId, kind, ct);
        return Ok(rows.Select(x => View(x, false)));
    }
    [HttpGet("all")]
    public async Task<IActionResult> All(
        CancellationToken ct)
    {
        var ownerId = Guid.Parse(
            User.FindFirstValue("sub")!);

        var rows = await categories.ListAllAsync(
            ownerId,
            ct);

        return Ok(rows.Select(x => View(x, false)));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Rename(
        Guid id,
        ChangeCategoryInput input,
        CancellationToken ct)
    {
        var ownerId = Guid.Parse(
            User.FindFirstValue("sub")!);

        var row = await categories.RenameAsync(
            ownerId,
            id,
            input,
            ct);

        return Ok(View(row, false));
    }

    [HttpPost("{id:guid}/archive")]
    public async Task<IActionResult> Archive(
        Guid id,
        ChangeCategoryInput input,
        [FromServices] TimeProvider clock,
        CancellationToken ct)
    {
        var ownerId = Guid.Parse(
            User.FindFirstValue("sub")!);

        await categories.ArchiveAsync(
            ownerId,
            id,
            input.ExpectedName,
            clock.GetUtcNow(),
            ct);

        return NoContent();
    }
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var ownerId = Guid.Parse(User.FindFirstValue("sub")!);
        return Ok(View(await categories.GetAsync(ownerId, id, ct), false));
    }

    private static object View(
        Category category,
        bool replayed) => new
    {
        category.Id,
        category.BookId,
        kind = category.Kind.ToString(),
        category.Name,
        category.ArchivedAt,
        replayed
    };
}
