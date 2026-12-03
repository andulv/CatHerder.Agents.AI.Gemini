using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class StreamingCorrectnessTests
{
    [Fact]
    public async Task TextDeltasPreserveWhitespaceAndUtf8AcrossSingleByteReads()
    {
        using var handler = new Endpoint(Sse(
            ("step.start", """{"index":0,"step":{"type":"model_output"}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"a"}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":" "}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":""}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"\n\t"}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"æ😀"}}"""),
            ("step.stop", """{"index":0}"""), Terminal()), true, chunkSize: 1);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var updates = await Read(client);
        Assert.Equal("a \n\tæ😀", string.Concat(updates.Select(u => u.Text)));
        Assert.Equal("a \n\tæ😀", updates.ToChatResponse().Text);
    }

    [Fact]
    public async Task CallWaitsForStopAndUsesFinalArguments()
    {
        var reducer = new GeminiSseEventReducer(null);
        Assert.Empty(Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c1","name":"lookup","arguments":{"value":"initial"}}}"""));
        Assert.Empty(Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"{\"value\":\""}}"""));
        Assert.Empty(Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"final\"}"}}"""));
        var call = Assert.Single(Reduce(reducer, "step.stop", """{"index":0}""").SelectMany(u => u.Contents).OfType<FunctionCallContent>());
        Assert.Equal("final", call.Arguments!["value"]?.ToString());
        Assert.Empty(Reduce(reducer, "step.stop", """{"index":0}"""));
        Assert.Empty(Reduce(reducer, "interaction.completed", """{"interaction":{"status":"requires_action"}}""").SelectMany(u => u.Contents).OfType<FunctionCallContent>());
    }

    [Fact]
    public void SnapshotDeltaWaitsForStop()
    {
        var reducer = new GeminiSseEventReducer(null);
        Assert.Empty(Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{}}}"""));
        Assert.Empty(Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"function_call","id":"c","name":"lookup","arguments":{"n":1}}}"""));
        Assert.Empty(Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"function_call","arguments":{"n":2}}}"""));
        var call = Assert.Single(Reduce(reducer, "step.stop", """{"index":0}""").SelectMany(u => u.Contents).OfType<FunctionCallContent>());
        Assert.Equal("2", call.Arguments!["n"]?.ToString());
    }

    [Fact]
    public void DuplicateCallIdsCannotProduceTwoExecutableCalls()
    {
        var reducer = new GeminiSseEventReducer(null);
        Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"same","name":"lookup","arguments":{}}}""");
        Reduce(reducer, "step.stop", """{"index":0}""");
        Assert.Throws<GeminiProtocolException>(() =>
        {
            Reduce(reducer, "step.start", """{"index":1,"step":{"type":"function_call","id":"same","name":"different","arguments":{}}}""");
            Reduce(reducer, "step.stop", """{"index":1}""");
        });
    }

    [Fact]
    public void ChangingCallIdentityIsRejected()
    {
        var reducer = new GeminiSseEventReducer(null);
        Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"first","name":"lookup","arguments":{}}}""");
        Assert.Throws<GeminiProtocolException>(() => Reduce(reducer, "step.delta",
            """{"index":0,"delta":{"type":"function_call","id":"second","arguments":{}}}"""));
    }

    [Fact]
    public async Task NonStreamingPreservesContentOrderAndWhitespace()
    {
        using var handler = new Endpoint("""
            {"id":"i","status":"requires_action","steps":[
              {"type":"thought","summary":[{"type":"text","text":"reason"}]},
              {"type":"model_output","content":[{"type":"text","text":"before"},{"type":"text","text":" "}]},
              {"type":"function_call","id":"c","name":"lookup","arguments":{}},
              {"type":"model_output","content":[{"type":"text","text":"after"}]}
            ]}
            """);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")]);
        var contents = Assert.Single(response.Messages).Contents;
        Assert.Collection(contents,
            x => Assert.Equal("reason", Assert.IsType<TextReasoningContent>(x).Text),
            x => Assert.Equal("before", Assert.IsType<TextContent>(x).Text),
            x => Assert.Equal(" ", Assert.IsType<TextContent>(x).Text),
            x => Assert.Equal("c", Assert.IsType<FunctionCallContent>(x).CallId),
            x => Assert.Equal("after", Assert.IsType<TextContent>(x).Text));
        Assert.Equal("before after", response.Text);
    }

    [Fact]
    public async Task AssistantReplayPreservesInterleavedCallOrder()
    {
        using var handler = new Endpoint(Ok);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        await client.GetResponseAsync([
            new ChatMessage(ChatRole.Assistant, [
                new TextContent("before"), new TextContent(" "),
                new FunctionCallContent("c", "lookup", new Dictionary<string, object?>()),
                new TextContent("after")]),
            new ChatMessage(ChatRole.Tool, [new FunctionResultContent("c", "result")])
        ]);
        var steps = JsonNode.Parse(handler.Body!)!["input"]!.AsArray();
        Assert.Equal(new[] { "model_output", "function_call", "model_output", "function_result" },
            steps.Select(x => x!["type"]!.GetValue<string>()));
        Assert.Equal("before", steps[0]!["content"]![0]!["text"]!.GetValue<string>());
        Assert.Equal(" ", steps[0]!["content"]![1]!["text"]!.GetValue<string>());
        Assert.Equal("after", steps[2]!["content"]![0]!["text"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task EnumeratesMessagesOnlyOnce(bool streaming)
    {
        using var handler = new Endpoint(streaming ? Sse(
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"ok"}}"""), Terminal()) : Ok, streaming);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var enumerated = false;
        IEnumerable<ChatMessage> Once()
        {
            if (enumerated) throw new InvalidOperationException("Messages enumerated twice.");
            enumerated = true;
            yield return new ChatMessage(ChatRole.User, "test");
        }
        if (streaming)
        {
            var updates = new List<ChatResponseUpdate>();
            await foreach (var update in client.GetStreamingResponseAsync(Once())) updates.Add(update);
            Assert.Equal("ok", updates.ToChatResponse().Text);
        }
        else Assert.Equal("ok", (await client.GetResponseAsync(Once())).Text);
        Assert.Equal("test", JsonNode.Parse(handler.Body!)!["input"]!.GetValue<string>());
    }

    [Fact]
    public async Task TruncatedJsonDoesNotContainSyntheticText()
    {
        using var handler = new Endpoint(Sse(
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"{\"key\":"}}"""),
            ("interaction.completed", """{"interaction":{"id":"i","status":"incomplete"}}""")), true);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var updates = await Read(client);
        Assert.Equal("{\"key\":", string.Concat(updates.Select(u => u.Text)));
        Assert.Equal(ChatFinishReason.Length, updates.ToChatResponse().FinishReason);
    }

    private static IReadOnlyList<ChatResponseUpdate> Reduce(GeminiSseEventReducer reducer, string type, string json)
        => reducer.Reduce(type, JsonNode.Parse(json)!.AsObject());

    private static async Task<List<ChatResponseUpdate>> Read(GeminiInteractionsChatClient client)
    {
        var updates = new List<ChatResponseUpdate>();
        await foreach (var u in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "test")])) updates.Add(u);
        return updates;
    }

    private static (string, string) Terminal() => ("interaction.completed", """{"interaction":{"id":"i","status":"completed"}}""");
    private static string Sse(params (string Type, string Data)[] frames)
        => string.Concat(frames.Select(f => $"event: {f.Type}\ndata: {f.Data}\n\n"));
    private const string Ok = """{"id":"i","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""";
    private static HttpClient Http(HttpMessageHandler handler) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid/v1beta/") };

    private sealed class Endpoint(string response, bool streaming = false, int chunkSize = 0) : HttpMessageHandler
    {
        public string? Body { get; private set; }
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = await request.Content!.ReadAsStringAsync(ct);
            HttpContent content = chunkSize > 0
                ? new StreamContent(new ChunkStream(Encoding.UTF8.GetBytes(response), chunkSize))
                : new StringContent(response, Encoding.UTF8);
            content.Headers.ContentType = new(streaming ? "text/event-stream" : "application/json");
            return new(HttpStatusCode.OK) { Content = content };
        }
    }

    private sealed class ChunkStream(byte[] data, int chunkSize) : MemoryStream(data)
    {
        public override int Read(byte[] buffer, int offset, int count) => base.Read(buffer, offset, Math.Min(count, chunkSize));
        public override int Read(Span<byte> buffer) => base.Read(buffer[..Math.Min(buffer.Length, chunkSize)]);
        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
            => base.ReadAsync(buffer, offset, Math.Min(count, chunkSize), ct);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
            => base.ReadAsync(buffer[..Math.Min(buffer.Length, chunkSize)], ct);
    }
}
