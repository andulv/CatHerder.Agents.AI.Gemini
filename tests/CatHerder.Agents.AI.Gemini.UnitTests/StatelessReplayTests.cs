using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Agents.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class StatelessReplayTests
{
    private const string Key = "gemini.interactions.replay";
    private const string Model = "mock";
    private const string FirstSteps = """
        [
          {"type":"thought","signature":"opaque-1","summary":[{"type":"text","text":"Think."}]},
          {"type":"google_search_call","id":"s","signature":"opaque-search","arguments":{"queries":["query"]}},
          {"type":"google_search_result","call_id":"s","signature":"opaque-result","result":[{"url":"https://example.com","title":"source"}]},
          {"type":"function_call","id":"c","name":"lookup","arguments":{"n":42},"signature":"opaque-call"}
        ]
        """;
    private const string FirstResponse = """
        {"id":"i1","model":"mock","status":"requires_action","steps":STEPS}
        """;
    private const string FinalResponse = """
        {"id":"i2","model":"mock","status":"completed","steps":[{"type":"thought","signature":"opaque-final"},{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}
        """;

    private static GeminiInteractionsChatClientOptions Defaults(bool? store)
        => new() { RequestDefaults = new() { Store = store } };
    private static ChatOptions Override(bool store)
        => new() { AdditionalProperties = new() { [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
            new GeminiInteractionsRequestOptions { Store = store } } };
    private static ChatMessage User() => new(ChatRole.User, "test");
    private static ChatMessage Result() => new(ChatRole.Tool, [new FunctionResultContent("c", "value")]);
    private static HttpClient Http(HttpMessageHandler endpoint)
        => new(endpoint, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
    private static string First(bool streaming) => streaming ? Sse(
        ("interaction.created", """{"interaction":{"id":"i1","model":"mock","status":"in_progress"}}"""),
        ("step.start", """{"index":0,"step":{"type":"thought"}}"""),
        ("step.delta", """{"index":0,"delta":{"type":"thought_summary","content":{"type":"text","text":"Think"}}}"""),
        ("step.delta", """{"index":0,"delta":{"type":"thought_summary","content":{"type":"text","text":"."}}}"""),
        ("step.delta", """{"index":0,"delta":{"type":"thought_signature","signature":"opaque-1"}}"""),
        ("step.stop", """{"index":0}"""),
        ("step.start", """{"index":1,"step":{"type":"google_search_call","id":"s","signature":""}}"""),
        ("step.delta", """{"index":1,"delta":{"type":"google_search_call","signature":"opaque-search","arguments":{"queries":["query"]}}}"""),
        ("step.stop", """{"index":1}"""),
        ("step.start", """{"index":2,"step":{"type":"google_search_result","call_id":"s","signature":""}}"""),
        ("step.delta", """{"index":2,"delta":{"type":"google_search_result","signature":"opaque-result","result":[{"url":"https://example.com","title":"source"}]}}"""),
        ("step.stop", """{"index":2}"""),
        ("step.start", """{"index":3,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{},"signature":"opaque-call"}}"""),
        ("step.delta", """{"index":3,"delta":{"type":"arguments_delta","arguments":"{\"n\":"}}"""),
        ("step.delta", """{"index":3,"delta":{"type":"arguments_delta","arguments":"42}"}}"""),
        ("step.stop", """{"index":3}"""),
        ("interaction.completed", """{"interaction":{"id":"i1","model":"mock","status":"requires_action"}}"""))
        : FirstResponse.Replace("STEPS", FirstSteps);
    private static string Final(bool streaming) => streaming ? Sse(
        ("interaction.created", """{"interaction":{"id":"i2","model":"mock","status":"in_progress"}}"""),
        ("step.start", """{"index":0,"step":{"type":"thought"}}"""),
        ("step.delta", """{"index":0,"delta":{"type":"thought_signature","signature":"opaque-final"}}"""),
        ("step.stop", """{"index":0}"""),
        ("step.start", """{"index":1,"step":{"type":"model_output"}}"""),
        ("step.delta", """{"index":1,"delta":{"type":"text","text":"o"}}"""),
        ("step.delta", """{"index":1,"delta":{"type":"text","text":"k"}}"""),
        ("step.stop", """{"index":1}"""),
        ("interaction.completed", """{"interaction":{"id":"i2","status":"completed"}}"""))
        : FinalResponse;
    private static string Sse(params (string Event, string Data)[] frames)
        => string.Concat(frames.Select(f => $"event: {f.Event}\ndata: {f.Data}\n\n"));

    [Theory]
    [InlineData(null)]
    [InlineData(true)]
    [InlineData(false)]
    public async Task StoragePolicyPreservesDefaultAndIds(bool? store)
    {
        using var endpoint = new Endpoint(false, FinalResponse);
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(store));
        var response = await client.GetResponseAsync([User()]);
        var body = JsonNode.Parse(Assert.Single(endpoint.Bodies))!;
        if (store is null) Assert.False(body.AsObject().ContainsKey("store"));
        else Assert.Equal(store.Value, body["store"]!.GetValue<bool>());
        Assert.Equal("i2", response.ResponseId);
        Assert.Equal(store == false ? null : "i2", response.ConversationId);
        Assert.Equal(store == false, response.Messages.Single().AdditionalProperties?.ContainsKey(Key) == true);
        Assert.Equal(store == false, body["input"] is JsonArray);
    }

    [Fact]
    public async Task PerRequestPolicyOverridesDefault()
    {
        using var endpoint = new Endpoint(false, FinalResponse);
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var options = Override(true);
        options.ConversationId = "previous";
        var response = await client.GetResponseAsync([User()], options);
        var body = JsonNode.Parse(Assert.Single(endpoint.Bodies))!;
        Assert.True(body["store"]!.GetValue<bool>());
        Assert.Equal("previous", body["previous_interaction_id"]!.GetValue<string>());
        Assert.Equal("i2", response.ConversationId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task RestoredAndBranchedHistoryReplaysExactProviderSteps(bool streaming)
    {
        using var endpoint = new Endpoint(streaming, First(streaming), Final(streaming), Final(streaming));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var first = await Read(client, [User()], streaming);
        Assert.Null(first.ConversationId);
        Assert.Equal("i1", first.ResponseId);
        var assistant = Assert.Single(first.Messages);
        var envelope = JsonNode.Parse(assistant.AdditionalProperties![Key]!.ToString()!)!;
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(FirstSteps), envelope["steps"]));
        var restored = JsonSerializer.Deserialize<ChatMessage>(
            JsonSerializer.Serialize(assistant, AIJsonUtilities.DefaultOptions), AIJsonUtilities.DefaultOptions)!;
        var history = new[] { User(), restored, Result() };

        var final = await Read(client, history, streaming);
        Assert.Equal("ok", final.Text);
        Assert.Null(final.ConversationId);
        var branch = await Read(client, [.. history, new ChatMessage(ChatRole.User, "branch")], streaming);
        Assert.Equal("ok", branch.Text);

        var expected = JsonNode.Parse(FirstSteps)!.AsArray();
        foreach (var captured in endpoint.Bodies.Skip(1))
        {
            var body = JsonNode.Parse(captured)!;
            Assert.False(body["store"]!.GetValue<bool>());
            Assert.False(body.AsObject().ContainsKey("previous_interaction_id"));
            var steps = body["input"]!.AsArray();
            Assert.Equal("user_input", steps[0]!["type"]!.GetValue<string>());
            for (var i = 0; i < expected.Count; i++)
                Assert.True(JsonNode.DeepEquals(expected[i], steps[i + 1]), $"Replay step {i} differs.");
            Assert.Equal("function_result", steps[5]!["type"]!.GetValue<string>());
            Assert.Equal("lookup", steps[5]!["name"]!.GetValue<string>());
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task StandardMeaiToolLoopWorksStatelessWithoutNameBridge(bool streaming)
    {
        using var endpoint = new Endpoint(streaming, First(streaming), Final(streaming));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        using var invoker = new FunctionInvokingChatClient(client);
        var observed = 0;
        var tool = AIFunctionFactory.Create((int n) => { observed = n; return n; }, name: "lookup");
        var options = new ChatOptions { Tools = [tool] };
        var response = await Read(invoker, [User()], streaming, options);
        Assert.Equal("ok", response.Text);
        Assert.Null(response.ConversationId);
        Assert.Equal(42, observed);
        Assert.Equal(2, endpoint.Bodies.Count);
        var input = JsonNode.Parse(endpoint.Bodies[1])!["input"]!.AsArray();
        Assert.Equal("opaque-1", input[1]!["signature"]!.GetValue<string>());
        Assert.Equal("lookup", input[5]!["name"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MafStatelessToolLoopUsesFullHistory(bool streaming)
    {
        using var endpoint = new Endpoint(streaming, First(streaming), Final(streaming));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var tool = AIFunctionFactory.Create((int n) => n, name: "lookup");
        var agent = client.AsAIAgent(tools: [tool]);
        var session = await agent.CreateSessionAsync();
        if (streaming)
        {
            var text = new List<string>();
            await foreach (var update in agent.RunStreamingAsync("test", session)) text.Add(update.Text);
            Assert.Equal("ok", string.Concat(text));
        }
        else Assert.Equal("ok", (await agent.RunAsync("test", session)).Text);
        Assert.Equal(2, endpoint.Bodies.Count);
        var input = JsonNode.Parse(endpoint.Bodies[1])!["input"]!.AsArray();
        Assert.Equal("opaque-1", input[1]!["signature"]!.GetValue<string>());
        Assert.Equal("lookup", input[5]!["name"]!.GetValue<string>());
    }

    [Fact]
    public async Task StatelessRejectsContinuationIdMissingHistoryAndForeignModel()
    {
        using var endpoint = new Endpoint(false, First(false));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var options = new ChatOptions { ConversationId = "previous" };
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetResponseAsync([User()], options));
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetResponseAsync([User(), new ChatMessage(ChatRole.Assistant, "legacy"), User()]));
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetResponseAsync([User(), Result()]));
        Assert.Empty(endpoint.Bodies);
        var first = await client.GetResponseAsync([User()]);
        var history = new[] { User(), first.Messages.Single(), Result() };
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetResponseAsync(history, new ChatOptions { ModelId = "different" }));
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetResponseAsync(history, Override(true)));
        Assert.Single(endpoint.Bodies);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MafSessionRetainsStatelessHistoryAcrossTurns(bool streaming)
    {
        using var endpoint = new Endpoint(streaming, Final(streaming), Final(streaming));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var agent = client.AsAIAgent();
        var session = await agent.CreateSessionAsync();
        if (streaming)
        {
            await foreach (var _ in agent.RunStreamingAsync("first", session)) { }
            await foreach (var _ in agent.RunStreamingAsync("second", session)) { }
        }
        else
        {
            await agent.RunAsync("first", session);
            await agent.RunAsync("second", session);
        }
        var input = JsonNode.Parse(endpoint.Bodies[1])!["input"]!.AsArray();
        Assert.Equal("first", input[0]!["content"]![0]!["text"]!.GetValue<string>());
        Assert.Equal("opaque-final", input[1]!["signature"]!.GetValue<string>());
        Assert.Equal("ok", input[2]!["content"]![0]!["text"]!.GetValue<string>());
        Assert.Equal("second", input[3]!["content"]![0]!["text"]!.GetValue<string>());
    }

    [Fact]
    public async Task InputEchoesAreNotRepeatedInReplayEnvelope()
    {
        using var endpoint = new Endpoint(false, """
            {"id":"i","status":"completed","steps":[{"type":"user_input","content":[{"type":"text","text":"echo"}]},{"type":"function_result","call_id":"c","result":"echo"},{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}
            """);
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        var result = await client.GetResponseAsync([User()]);
        var envelope = JsonNode.Parse(result.Messages.Single().AdditionalProperties![Key]!.ToString()!)!;
        Assert.Equal("model_output", Assert.Single(envelope["steps"]!.AsArray())!["type"]!.GetValue<string>());
    }

    [Theory]
    [InlineData("missing-start")]
    [InlineData("missing-stop")]
    [InlineData("unknown-field")]
    [InlineData("missing-signature")]
    public async Task AmbiguousStatelessStreamRejectsInsteadOfLosingReplayData(string kind)
    {
        var events = new List<(string, string)>();
        if (kind != "missing-start")
            events.Add(("step.start", kind == "missing-signature"
                ? """{"index":0,"step":{"type":"thought"}}"""
                : """{"index":0,"step":{"type":"model_output"}}"""));
        if (kind != "missing-signature")
            events.Add(("step.delta", kind == "unknown-field"
                ? """{"index":0,"delta":{"type":"text","text":"ok","unknown":"opaque"}}"""
                : """{"index":0,"delta":{"type":"text","text":"ok"}}"""));
        if (kind != "missing-stop") events.Add(("step.stop", """{"index":0}"""));
        events.Add(("interaction.completed", """{"interaction":{"id":"i","status":"completed"}}"""));
        using var endpoint = new Endpoint(true, Sse(events.ToArray()));
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, Model, Defaults(false));
        await Assert.ThrowsAsync<GeminiProtocolException>(() => Read(client, [User()], true));
    }

    private static async Task<ChatResponse> Read(IChatClient client, IEnumerable<ChatMessage> messages,
        bool streaming, ChatOptions? options = null)
    {
        if (!streaming) return await client.GetResponseAsync(messages, options);
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync(messages, options))
        {
            Assert.Null(update.ConversationId);
            updates.Add(update);
        }
        return updates.ToChatResponse();
    }

    private sealed class Endpoint(bool streaming, params string[] responses) : HttpMessageHandler
    {
        private readonly Queue<string> _responses = new(responses);
        internal List<string> Bodies { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Bodies.Add(await request.Content!.ReadAsStringAsync(ct));
            return new(HttpStatusCode.OK) { Content = new StringContent(_responses.Dequeue(), Encoding.UTF8,
                streaming ? "text/event-stream" : "application/json") };
        }
    }
}
