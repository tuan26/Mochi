using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Kemigo.Core;

public sealed record ChatMessage(string Role, string Content);

/// <param name="Text">Đoạn chữ mới; null ở sự kiện cuối.</param>
/// <param name="RemainingVnd">Hạn mức còn lại, chỉ có ở sự kiện cuối.</param>
public sealed record ChatChunk(string? Text, double? RemainingVnd = null);

/// <summary>Lỗi có lời nhắn hiển thị được cho người dùng.</summary>
public sealed class ChatException(string message) : Exception(message);

public sealed class ChatClient(HttpClient http, Uri gateway, string token)
{
    // Khớp với giới hạn của Gateway.
    private const int MaxMessages = 11, MaxChars = 12_000;

    /// <summary>Bắt buộc HTTPS, trừ khi Gateway chạy ngay trên máy này.</summary>
    public static bool TryParseGateway(string text, out Uri gateway) =>
        Uri.TryCreate(text.Trim().TrimEnd('/') + "/", UriKind.Absolute, out gateway!)
        && (gateway.Scheme == Uri.UriSchemeHttps || (gateway.Scheme == Uri.UriSchemeHttp && gateway.IsLoopback));

    public async IAsyncEnumerable<ChatChunk> Ask(IReadOnlyList<ChatMessage> history, [EnumeratorCancellation] CancellationToken cancel)
    {
        using var request = Post("v1/chat", new { messages = Recent(history) });
        using var response = await Send(request, cancel);
        if (!response.IsSuccessStatusCode) throw new ChatException(await Explain(response, cancel));

        using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(cancel));
        while (await ReadLine(reader, cancel) is { } line)
        {
            if (!line.StartsWith("data: ")) continue;
            using var json = JsonDocument.Parse(line[6..]);
            var data = json.RootElement;
            switch (data.GetProperty("type").GetString())
            {
                case "delta": yield return new(data.GetProperty("text").GetString()); break;
                case "done": yield return new(null, data.GetProperty("remaining_vnd").GetDouble()); yield break;
                case "error": throw new ChatException(data.GetProperty("text").GetString()!);
            }
        }
        throw new ChatException("Kết nối bị ngắt giữa chừng. Bạn thử lại nhé.");
    }

    /// <summary>Nhờ AI đề xuất cách sửa Excel. Đề xuất chưa đáng tin: phải qua PlanGuard và người dùng đồng ý.</summary>
    /// <returns>Plan, hoặc Question nếu AI cần hỏi thêm.</returns>
    public async Task<(EditPlan? Plan, string? Question)> PlanExcel(string request, string sheet, CancellationToken cancel)
    {
        using var message = Post("v1/excel-plan", new { request, sheet });
        using var response = await Send(message, cancel);
        if (!response.IsSuccessStatusCode) throw new ChatException(await Explain(response, cancel));
        PlanReply? reply;
        try { reply = await response.Content.ReadFromJsonAsync<PlanReply>(JsonSerializerOptions.Web, cancel); }
        catch (JsonException) { reply = null; }
        if (reply?.Edits is { Count: > 0 } edits && edits.All(e => e is { Range: not null, Content: not null }))
            return (new(reply.Summary ?? "", edits), null);
        return (null, string.IsNullOrEmpty(reply?.Question) ? throw new ChatException("Kemigo chưa hiểu câu trả lời của AI. Bạn thử lại nhé.") : reply.Question);
    }

    private sealed record PlanReply(string? Summary, List<ExcelEdit>? Edits, string? Question);

    private HttpRequestMessage Post(string path, object body) => new(HttpMethod.Post, new Uri(gateway, path))
    {
        Content = JsonContent.Create(body, options: JsonSerializerOptions.Web),
        Headers = { Authorization = new AuthenticationHeaderValue("Bearer", token) },
    };

    /// <summary>Chỉ gửi các lượt gần nhất, để không tốn tiền cho phần hội thoại cũ.</summary>
    internal static IReadOnlyList<ChatMessage> Recent(IReadOnlyList<ChatMessage> history)
    {
        var start = history.Count;
        var chars = 0;
        while (start > 0 && history.Count - start < MaxMessages && (chars += history[start - 1].Content.Length) <= MaxChars) start--;
        // Luôn bắt đầu bằng lời của người dùng.
        while (start < history.Count && history[start].Role != "user") start++;
        return history.Skip(start).ToList();
    }

    private async Task<HttpResponseMessage> Send(HttpRequestMessage request, CancellationToken cancel)
    {
        try { return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancel); }
        catch (HttpRequestException) { throw new ChatException("Không kết nối được máy chủ Kemigo. Bạn kiểm tra mạng nhé."); }
        catch (TaskCanceledException) when (!cancel.IsCancellationRequested) { throw new ChatException("Máy chủ Kemigo trả lời quá lâu. Bạn thử lại nhé."); }
    }

    private static async Task<string?> ReadLine(StreamReader reader, CancellationToken cancel)
    {
        try { return await reader.ReadLineAsync(cancel); }
        catch (Exception e) when (e is IOException or HttpRequestException) { throw new ChatException("Kết nối bị ngắt giữa chừng. Bạn thử lại nhé."); }
    }

    private static async Task<string> Explain(HttpResponseMessage response, CancellationToken cancel)
    {
        if (response.StatusCode == HttpStatusCode.UnprocessableEntity) return "Câu hỏi quá dài. Bạn rút ngắn lại nhé.";
        try
        {
            using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancel));
            if (json.RootElement.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                return detail.GetString()!;
        }
        catch (JsonException) { }
        return $"Máy chủ Kemigo báo lỗi {(int)response.StatusCode}.";
    }
}
