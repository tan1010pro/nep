using System.Net.Http.Headers;

using System.Net.Http.Json;

using System.Text.Json;

using Expense.Application.Auth;

using Expense.Application.Reports;

 

namespace Expense.Infrastructure.OpenAI;

 

public sealed class OpenAiReportAdvice(HttpClient http) : IReportAdvice

{

    public async Task<string> GetAdviceAsync(MonthlyReport report, CancellationToken ct)

    {

        var key = Environment.GetEnvironmentVariable("OPENAI_API_KEY");

        var model = Environment.GetEnvironmentVariable("OPENAI_MODEL");

        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model))

            throw new AppException("ai_not_configured", "Backend chưa cấu hình OpenAI.", 503);

 

        using var request = new HttpRequestMessage(HttpMethod.Post, "https://api.openai.com/v1/responses");

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);

        request.Content = JsonContent.Create(new

        {

            model,

            store = false,

            instructions = "Bạn là trợ lý thu chi. Viết tiếng Việt ngắn gọn, tối đa ba gợi ý thực tế. Chỉ dựa trên số tổng hợp được cung cấp; không bịa danh mục hoặc xu hướng. Không đưa lời khuyên đầu tư.",

            input = $"Tháng {report.Month}/{report.Year}; tổng thu {report.IncomeVnd} VND; tổng chi {report.ExpenseVnd} VND; chênh lệch {report.DifferenceVnd} VND; số giao dịch {report.TransactionCount}.",

            max_output_tokens = 800

        });

 

        try

        {

            using var response = await http.SendAsync(request, ct);

            if (!response.IsSuccessStatusCode)

                throw new AppException("ai_unavailable", "Chưa lấy được gợi ý AI. Thử lại sau.", 503);

            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

            var root = json.RootElement;

            if (!root.TryGetProperty("status", out var status) || status.GetString() != "completed" ||

                !root.TryGetProperty("output", out var output))

                throw new AppException("ai_incomplete", "AI chưa hoàn thành câu trả lời. Thử lại sau.", 503);

            var parts = new List<string>();

            foreach (var item in output.EnumerateArray())

            {

                if (!item.TryGetProperty("type", out var type) || type.GetString() != "message" ||

                    !item.TryGetProperty("content", out var content)) continue;

                foreach (var part in content.EnumerateArray())

                    if (part.TryGetProperty("type", out var partType) && partType.GetString() == "output_text" &&

                        part.TryGetProperty("text", out var text) && !string.IsNullOrWhiteSpace(text.GetString()))

                        parts.Add(text.GetString()!);

            }

            if (parts.Count == 0)

                throw new AppException("ai_empty", "AI không trả về gợi ý. Thử lại sau.", 503);

            return string.Join("\n", parts);

        }

        catch (OperationCanceledException) when (!ct.IsCancellationRequested)

        { throw new AppException("ai_timeout", "AI phản hồi quá lâu. Thử lại sau.", 504); }

        catch (HttpRequestException)

        { throw new AppException("ai_unavailable", "Không kết nối được AI. Thử lại sau.", 503); }

        catch (JsonException)

        { throw new AppException("ai_invalid_response", "Phản hồi AI không hợp lệ. Thử lại sau.", 502); }

    }

}