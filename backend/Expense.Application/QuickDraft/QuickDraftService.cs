using Expense.Application.Auth;

namespace Expense.Application.QuickDraft;

public sealed record QuickDraft(string? Kind, long? AmountVnd, string? OccurredOn, string? Note);

public interface IQuickDraftAi
{
    Task<QuickDraft> ExtractAsync(string text, byte[]? image, CancellationToken ct);
    Task<string> TranscribeAsync(Stream audio, CancellationToken ct);
}

public sealed class QuickDraftService(IQuickDraftAi ai)
{
    public Task<QuickDraft> FromTextAsync(string? input, CancellationToken ct)
    {
        var text = input?.Trim();
        if (string.IsNullOrWhiteSpace(text) || text.Length > 500)
            throw new AppException("invalid_text", "Nhập nội dung từ 1 đến 500 ký tự.");
        return ai.ExtractAsync(text, null, ct);
    }

    public async Task<QuickDraft> FromAudioAsync(Stream audio, CancellationToken ct)
    {
        var text = await ai.TranscribeAsync(audio, ct);
        return await ai.ExtractAsync(text, null, ct);
    }

    public Task<QuickDraft> FromReceiptAsync(byte[] image, CancellationToken ct)
    {
        if (image.Length < 3 || image[0] != 0xff || image[1] != 0xd8 || image[2] != 0xff)
            throw new AppException("invalid_image", "Ảnh phải có định dạng JPEG.");
        return ai.ExtractAsync("Đọc hóa đơn này và tạo bản nháp khoản Chi.", image, ct);
    }
}
