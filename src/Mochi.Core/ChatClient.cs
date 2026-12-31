using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;

namespace Mochi.Core;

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
        using var request = new HttpRequestMessage(HttpMethod.Post, new Uri(gateway, "v1/chat"))
        {
            Content = JsonContent.Create(new { messages = Recent(history) }, options: JsonSerializerOptions.Web),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);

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
        catch (HttpRequestException) { throw new ChatException("Không kết nối được máy chủ Mochi. Bạn kiểm tra mạng nhé."); }
        catch (TaskCanceledException) when (!cancel.IsCancellationRequested) { throw new ChatException("Máy chủ Mochi trả lời quá lâu. Bạn thử lại nhé."); }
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
        return $"Máy chủ Mochi báo lỗi {(int)response.StatusCode}.";
    }
}
