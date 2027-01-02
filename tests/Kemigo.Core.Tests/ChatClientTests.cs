using System.Net;
using System.Text;
using Kemigo.Core;
using Xunit;

namespace Kemigo.Core.Tests;

public class ChatClientTests
{
    private sealed class Fake(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public string? Sent;
        public HttpRequestMessage? Request;
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancel)
        {
            (Request, Sent) = (request, await request.Content!.ReadAsStringAsync(cancel));
            return new(status) { Content = new StringContent(body, Encoding.UTF8) };
        }
    }

    private static async Task<List<ChatChunk>> Ask(Fake fake)
    {
        var client = new ChatClient(new HttpClient(fake), new Uri("https://m.test/"), "tok");
        var chunks = new List<ChatChunk>();
        await foreach (var c in client.Ask([new("user", "chào")], default)) chunks.Add(c);
        return chunks;
    }

    [Fact]
    public async Task Reads_the_stream()
    {
        var fake = new Fake(HttpStatusCode.OK,
            "data: {\"type\":\"delta\",\"text\":\"Chào \"}\n\ndata: {\"type\":\"delta\",\"text\":\"bạn\"}\n\ndata: {\"type\":\"done\",\"cost_vnd\":5,\"remaining_vnd\":7995.0}\n\n");
        var chunks = await Ask(fake);
        Assert.Equal("Chào bạn", string.Concat(chunks.Select(c => c.Text)));
        Assert.Equal(7995, chunks[^1].RemainingVnd);
        Assert.Equal("https://m.test/v1/chat", fake.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer tok", fake.Request.Headers.Authorization!.ToString());
        Assert.Contains("\"role\":\"user\"", fake.Sent);
    }

    [Theory]
    [InlineData(HttpStatusCode.PaymentRequired, "{\"detail\":\"hết hạn mức\"}", "hết hạn mức")]
    [InlineData(HttpStatusCode.BadGateway, "<html>", "Máy chủ Kemigo báo lỗi 502.")]
    [InlineData(HttpStatusCode.OK, "data: {\"type\":\"error\",\"text\":\"AI bận\"}\n\n", "AI bận")]
    [InlineData(HttpStatusCode.OK, "data: {\"type\":\"delta\",\"text\":\"nửa\"}\n\n", "Kết nối bị ngắt giữa chừng. Bạn thử lại nhé.")]
    public async Task Explains_failures(HttpStatusCode status, string body, string message) =>
        Assert.Equal(message, (await Assert.ThrowsAsync<ChatException>(() => Ask(new Fake(status, body)))).Message);

    [Theory]
    [InlineData("https://ai.example.com", true)]
    [InlineData("http://localhost:8000", true)]
    [InlineData("http://ai.example.com", false)]
    [InlineData("ftp://localhost", false)]
    [InlineData("", false)]
    public void Requires_https_except_on_this_machine(string url, bool ok) => Assert.Equal(ok, ChatClient.TryParseGateway(url, out _));

    [Fact]
    public void Sends_only_recent_turns()
    {
        var history = Enumerable.Range(0, 31).Select(i => new ChatMessage(i % 2 == 0 ? "user" : "assistant", $"{i}")).ToList();
        var recent = ChatClient.Recent(history);
        Assert.Equal((11, "user", "30"), (recent.Count, recent[0].Role, recent[^1].Content));

        var big = new List<ChatMessage> { new("user", new('a', 7000)), new("assistant", new('b', 7000)), new("user", "mới") };
        Assert.Equal("mới", Assert.Single(ChatClient.Recent(big)).Content);
    }

    [Fact]
    public async Task Reads_excel_plans()
    {
        static ChatClient Client(string body) => new(new HttpClient(new Fake(HttpStatusCode.OK, body)), new Uri("https://m.test/"), "tok");
        var (plan, _) = await Client("{\"summary\":\"s\",\"edits\":[{\"range\":\"D2\",\"content\":\"=B2\"}],\"question\":\"\"}").PlanExcel("a", "b", default);
        Assert.Equal(new ExcelEdit("D2", "=B2"), Assert.Single(plan!.Edits));
        Assert.Equal("Cột nào?", (await Client("{\"edits\":[],\"question\":\"Cột nào?\"}").PlanExcel("a", "b", default)).Question);
        await Assert.ThrowsAsync<ChatException>(() => Client("{\"edits\":[{\"range\":\"D2\"}]}").PlanExcel("a", "b", default));
        await Assert.ThrowsAsync<ChatException>(() => Client("{}").PlanExcel("a", "b", default));
    }
}
