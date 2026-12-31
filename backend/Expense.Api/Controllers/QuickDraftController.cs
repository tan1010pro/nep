using Expense.Application.Auth;
using Expense.Application.QuickDraft;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Expense.Api.Controllers;

[Authorize, ApiController, Route("api/books/me/quick-draft")]
[EnableRateLimiting("advice")]
public sealed class QuickDraftController(QuickDraftService drafts) : ControllerBase
{
    public sealed record TextInput(string? Text);

    [HttpPost("text")]
    public async Task<IActionResult> Text([FromBody] TextInput input, CancellationToken ct) =>
        Ok(await drafts.FromTextAsync(input.Text, ct));

    [HttpPost("audio"), RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Audio([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 5_000_000 ||
            !string.Equals(Path.GetExtension(file.FileName), ".m4a", StringComparison.OrdinalIgnoreCase))
            throw new AppException("invalid_audio", "Chọn bản ghi M4A không quá 5 MB.");
        await using var stream = file.OpenReadStream();
        return Ok(await drafts.FromAudioAsync(stream, ct));
    }

    [HttpPost("receipt"), RequestSizeLimit(6_000_000)]
    public async Task<IActionResult> Receipt([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length is <= 0 or > 5_000_000)
            throw new AppException("invalid_image", "Chọn ảnh JPEG không quá 5 MB.");
        await using var input = file.OpenReadStream();
        using var memory = new MemoryStream();
        await input.CopyToAsync(memory, ct);
        return Ok(await drafts.FromReceiptAsync(memory.ToArray(), ct));
    }
}
