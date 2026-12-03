using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Agents.AI;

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
    public void CallWaitsForStopAndUsesFinalArguments()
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

    [Fact]
    public async Task StreamingAndNonStreamingMixedContentHaveEquivalentOrder()
    {
        const string image = """{"type":"image","mime_type":"image/png","data":"AQID"}""";
        using var nonstream = new Endpoint("""
            {"id":"i","status":"requires_action","steps":[
              {"type":"thought","summary":[{"type":"text","text":"reason"}]},
              {"type":"model_output","content":[{"type":"text","text":"before "},IMAGE]},
              {"type":"function_call","id":"c1","name":"lookup","arguments":{"n":1}},
              {"type":"function_call","id":"c2","name":"lookup","arguments":{"n":2}},
              {"type":"model_output","content":[{"type":"text","text":"after"}]}
            ]}
            """.Replace("IMAGE", image));
        using var stream = new Endpoint(Sse(
            ("step.start", """{"index":0,"step":{"type":"thought","summary":[{"type":"text","text":"reason"}]}}"""),
            ("step.stop", """{"index":0}"""),
            ("step.start", """{"index":1,"step":{"type":"model_output"}}"""),
            ("step.delta", """{"index":1,"delta":{"type":"text","text":"before "}}"""),
            ("step.delta", "{\"index\":1,\"delta\":" + image + "}"),
            ("step.stop", """{"index":1}"""),
            ("step.start", """{"index":2,"step":{"type":"function_call","id":"c1","name":"lookup","arguments":{"n":1}}}"""),
            ("step.stop", """{"index":2}"""),
            ("step.start", """{"index":3,"step":{"type":"function_call","id":"c2","name":"lookup","arguments":{}}}"""),
            ("step.delta", """{"index":3,"delta":{"type":"arguments_delta","arguments":"{\"n\":2}"}}"""),
            ("step.stop", """{"index":3}"""),
            ("step.start", """{"index":4,"step":{"type":"model_output"}}"""),
            ("step.delta", """{"index":4,"delta":{"type":"text","text":"after"}}"""),
            ("step.stop", """{"index":4}"""),
            ("interaction.completed", """{"interaction":{"id":"i","status":"requires_action"}}""")), true);
        using var http1 = Http(nonstream);
        using var http2 = Http(stream);
        using var client1 = new GeminiInteractionsChatClient(http1, "mock");
        using var client2 = new GeminiInteractionsChatClient(http2, "mock");
        var response = await client1.GetResponseAsync([new ChatMessage(ChatRole.User, "test")]);
        var updates = await Read(client2);
        string Describe(AIContent item) => item switch
        {
            TextContent t => "text:" + t.Text,
            TextReasoningContent t => "thought:" + t.Text,
            DataContent d => "image:" + Convert.ToBase64String(d.Data.Span),
            FunctionCallContent f => "call:" + f.CallId + ":" + f.Arguments!["n"],
            _ => item.GetType().Name,
        };
        var expected = new[] { "thought:reason", "text:before ", "image:AQID", "call:c1:1", "call:c2:2", "text:after" };
        Assert.Equal(expected, response.Messages.SelectMany(m => m.Contents).Select(Describe));
        Assert.Equal(expected, updates.SelectMany(u => u.Contents).Select(Describe));
        Assert.Equal(ChatFinishReason.ToolCalls, response.FinishReason);
        Assert.Equal(ChatFinishReason.ToolCalls, updates.ToChatResponse().FinishReason);
    }

    [Theory]
    [InlineData("incomplete")]
    [InlineData("content_filter")]
    public void TruncatedUnfinishedCallIsNotExecutable(string status)
    {
        var reducer = new GeminiSseEventReducer(null);
        Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{"n":1}}}""");
        Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"{\"n\":"}}""");
        var updates = Reduce(reducer, "interaction.completed", JsonSerializer.Serialize(new { interaction = new { status } }));
        Assert.Empty(updates.SelectMany(u => u.Contents).OfType<FunctionCallContent>());
        Assert.Equal(status == "incomplete" ? ChatFinishReason.Length : ChatFinishReason.ContentFilter, Assert.Single(updates).FinishReason);
    }

    [Fact]
    public void MalformedReplacementCannotFallBackToInitialArguments()
    {
        var reducer = new GeminiSseEventReducer(null);
        Assert.Empty(Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{"n":1}}}"""));
        Reduce(reducer, "step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"{\"n\":"}}""");
        Assert.Throws<GeminiProtocolException>(() => Reduce(reducer, "step.stop", """{"index":0}"""));
    }

    [Fact]
    public void CompletedStepRejectsLateArgumentChanges()
    {
        var reducer = new GeminiSseEventReducer(null);
        Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{}}}""");
        Assert.Single(Reduce(reducer, "step.stop", """{"index":0}""").SelectMany(u => u.Contents).OfType<FunctionCallContent>());
        Assert.Throws<GeminiProtocolException>(() => Reduce(reducer, "step.delta",
            """{"index":0,"delta":{"type":"function_call","arguments":{"n":2}}}"""));
    }

    [Fact]
    public void DuplicateTerminalDoesNotRepeatCallOrUsage()
    {
        var reducer = new GeminiSseEventReducer(null);
        Reduce(reducer, "step.start", """{"index":0,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{}}}""");
        Reduce(reducer, "step.stop", """{"index":0}""");
        const string terminal = """{"interaction":{"status":"requires_action","usage":{"total_tokens":5}}}""";
        var first = Reduce(reducer, "interaction.completed", terminal);
        Assert.Single(first.SelectMany(u => u.Contents).OfType<UsageContent>());
        Assert.Empty(Reduce(reducer, "interaction.completed", terminal));
    }

    [Fact]
    public async Task NonStreamingDuplicateCallIdsAreRejected()
    {
        using var handler = new Endpoint("""
            {"status":"requires_action","steps":[
              {"type":"function_call","id":"same","name":"lookup","arguments":{}},
              {"type":"function_call","id":"same","name":"lookup","arguments":{}}
            ]}
            """);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        await Assert.ThrowsAsync<GeminiProtocolException>(() =>
            client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")]));
    }

    [Fact]
    public async Task UnsupportedRoleFailsBeforeHttp()
    {
        using var handler = new Endpoint(Ok);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.GetResponseAsync([new ChatMessage(new ChatRole("custom"), "test")]));
        Assert.Null(handler.Body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MafInvokesEachCompleteCallOnceWithFinalArguments(bool streaming)
    {
        var first = streaming ? Sse(
            ("interaction.created", """{"interaction":{"id":"i1","status":"in_progress","model":"mock"}}"""),
            ("step.start", """{"index":0,"step":{"type":"function_call","id":"c1","name":"lookup","arguments":{"n":0}}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"{\"n\":1}"}}"""),
            ("step.stop", """{"index":0}"""),
            ("step.stop", """{"index":0}"""),
            ("step.start", """{"index":1,"step":{"type":"function_call","id":"c2","name":"lookup","arguments":{}}}"""),
            ("step.delta", """{"index":1,"delta":{"type":"arguments_delta","arguments":"{\"n\":2}"}}"""),
            ("step.stop", """{"index":1}"""),
            ("interaction.completed", """{"interaction":{"id":"i1","status":"requires_action"}}"""))
            : """{"id":"i1","status":"requires_action","steps":[{"type":"function_call","id":"c1","name":"lookup","arguments":{"n":1}},{"type":"function_call","id":"c2","name":"lookup","arguments":{"n":2}}]}""";
        var second = streaming ? Sse(
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"ok"}}"""),
            Terminal()) : Ok;
        using var handler = new QueueEndpoint(streaming, first, second);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var observed = new System.Collections.Concurrent.ConcurrentBag<int>();
        var tool = AIFunctionFactory.Create((int n) => { observed.Add(n); return n; }, name: "lookup");
        var agent = client.AsAIAgent(tools: [tool]);
        var session = await agent.CreateSessionAsync();
        if (streaming)
        {
            var updates = new List<string>();
            await foreach (var update in agent.RunStreamingAsync("test", session)) updates.Add(update.Text);
            Assert.Equal("ok", string.Concat(updates));
        }
        else Assert.Equal("ok", (await agent.RunAsync("test", session)).Text);
        Assert.Equal(new[] { 1, 2 }, observed.Order());
        Assert.Equal(2, handler.Bodies.Count);
        var followup = JsonNode.Parse(handler.Bodies[1])!["input"]!.AsArray();
        var results = followup.Where(n => n!["type"]!.GetValue<string>() == "function_result").ToArray();
        Assert.Equal(2, results.Length);
        Assert.All(results, n => Assert.Equal("lookup", n!["name"]!.GetValue<string>()));
    }

    [Fact]
    public async Task StreamingUsesOptInTierAndImageResponseFormat()
    {
        using var handler = new Endpoint(Sse(
            ("step.start", """{"index":0,"step":{"type":"model_output"}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"text","text":"caption"}}"""),
            ("step.delta", """{"index":0,"delta":{"type":"image","mime_type":"image/png","data":"AQID"}}"""),
            ("step.stop", """{"index":0}"""), Terminal()), true);
        using var http = Http(handler);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions { AdditionalProperties = new()
        {
            [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                new GeminiInteractionsRequestOptions
                {
                    ServiceTier = "standard",
                    ImageOutput = new() { IncludeText = true },
                },
        } };
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "test")], options))
            updates.Add(update);
        var body = JsonNode.Parse(handler.Body!)!;
        Assert.Equal("standard", body["service_tier"]!.GetValue<string>());
        Assert.Equal("image", body["response_format"]![1]!["type"]!.GetValue<string>());
        Assert.Equal("caption", string.Concat(updates.Select(u => u.Text)));
        Assert.Single(updates.SelectMany(u => u.Contents).OfType<DataContent>());
    }

    private sealed class QueueEndpoint(bool streaming, params string[] responses) : HttpMessageHandler
    {
        private readonly Queue<string> _responses = new(responses);
        public List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
            return new(HttpStatusCode.OK)
            {
                Content = new StringContent(_responses.Dequeue(), Encoding.UTF8,
                    streaming ? "text/event-stream" : "application/json"),
            };
        }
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
