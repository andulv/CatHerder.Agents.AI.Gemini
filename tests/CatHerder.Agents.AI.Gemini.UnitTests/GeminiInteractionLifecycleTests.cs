using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public class GeminiInteractionLifecycleTests
{
    [Fact]
    public async Task StartPollCancelDeleteUseExplicitMethodsAndRevision()
    {
        var endpoint = new Endpoint(
            Json("""{"id":"v1_test","status":"in_progress"}"""),
            Json("""{"id":"v1_test","status":"in_progress"}"""),
            Json("""{"id":"v1_test","status":"requires_action","model":"gemini-probe","usage":{"total_tokens":12},"steps":[]}"""),
            Json("""{"id":"v1_test","status":"cancelled"}"""),
            new HttpResponseMessage(HttpStatusCode.NoContent));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        var started = await client.StartBackgroundAsync([new ChatMessage(ChatRole.User, "hello")],
            new ChatOptions { MaxOutputTokens = 64 });
        Assert.True(started.IsInProgress);
        var snapshot = await client.WaitAsync(started.Id, TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(5));
        Assert.Equal("requires_action", snapshot.Status);
        Assert.Equal("gemini-probe", snapshot.ModelId);
        Assert.Equal(12L, snapshot.Usage!.TotalTokenCount);
        Assert.Equal(JsonValueKind.Array, snapshot.RawRepresentation.GetProperty("steps").ValueKind);
        Assert.Equal("cancelled", (await client.CancelAsync(started.Id)).Status);
        await client.DeleteAsync(started.Id);

        Assert.Equal(new[] { "POST /v1beta/interactions", "GET /v1beta/interactions/v1_test",
            "GET /v1beta/interactions/v1_test", "POST /v1beta/interactions/v1_test/cancel",
            "DELETE /v1beta/interactions/v1_test" }, endpoint.Requests.Select(r => r.Method + " " + r.Path));
        var body = JsonNode.Parse(endpoint.Requests[0].Body!)!;
        Assert.True(body["background"]!.GetValue<bool>());
        Assert.True(body["store"]!.GetValue<bool>());
        Assert.False(body["stream"]!.GetValue<bool>());
        Assert.Equal(64, body["generation_config"]!["max_output_tokens"]!.GetValue<int>());
        Assert.All(endpoint.Requests, r => Assert.Equal("2026-05-20", r.Revision));
        Assert.All(endpoint.Requests.Skip(1), r => Assert.Null(r.Body));
    }

    [Theory]
    [InlineData("completed")]
    [InlineData("failed")]
    [InlineData("cancelled")]
    [InlineData("incomplete")]
    [InlineData("requires_continuation")]
    public async Task PollReturnsNonRunningStateWithoutRetry(string status)
    {
        var endpoint = new Endpoint(Json(JsonSerializer.Serialize(new { id = "i", status, error = new { code = "probe" } })));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        var result = await client.WaitAsync("i", TimeSpan.FromMilliseconds(1), TimeSpan.FromSeconds(2));
        Assert.Equal(status, result.Status);
        Assert.False(result.IsInProgress);
        Assert.Equal("probe", result.RawRepresentation.GetProperty("error").GetProperty("code").GetString());
        Assert.Single(endpoint.Requests);
    }

    [Theory]
    [InlineData(401)]
    [InlineData(404)]
    [InlineData(409)]
    [InlineData(429)]
    public async Task HttpFailureRetainsMetadataAndDoesNotRetry(int code)
    {
        var endpoint = new Endpoint(Json("""{"error":{"code":"probe","message":"denied","status":"FAILED"}}""", (HttpStatusCode)code));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        var error = await Assert.ThrowsAsync<GeminiApiException>(() => client.GetAsync("i"));
        Assert.Equal((HttpStatusCode)code, error.StatusCode);
        Assert.Equal("probe", error.ProviderCode);
        Assert.Equal("FAILED", error.ProviderStatus);
        Assert.Single(endpoint.Requests);
    }

    [Theory]
    [InlineData("..")]
    [InlineData("a/b")]
    [InlineData("a?x=y")]
    [InlineData("a%2fb")]
    [InlineData("")]
    public async Task RejectInvalidResourceBeforeHttp(string id)
    {
        var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetAsync(id));
        Assert.Empty(endpoint.Requests);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{")]
    [InlineData("""{"id":"other","status":"completed"}""")]
    [InlineData("""{"id":"i","status":"new_unknown_status"}""")]
    public async Task RejectMalformedOrMismatchedSnapshot(string body)
    {
        var endpoint = new Endpoint(Json(body));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        await Assert.ThrowsAsync<GeminiProtocolException>(() => client.GetAsync("i"));
        Assert.Single(endpoint.Requests);
    }

    [Fact]
    public async Task LocalWaitTimeoutAndCancellationDoNotCancelServer()
    {
        var endpoint = new Endpoint(Json("""{"id":"i","status":"in_progress"}"""));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        await Assert.ThrowsAsync<TimeoutException>(() =>
            client.WaitAsync("i", TimeSpan.FromMinutes(1), TimeSpan.FromMilliseconds(30)));
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            client.WaitAsync("i", TimeSpan.FromSeconds(1), TimeSpan.FromMinutes(1), cancelled.Token));
        Assert.All(endpoint.Requests, r => Assert.Equal("GET", r.Method));
        Assert.True(endpoint.Requests.Count <= 1);
    }

    [Fact]
    public async Task DisconnectThenResumeDeduplicatesCommittedDataAndNeverRecreates()
    {
        var first = Frame("""{"event_type":"step.delta","event_id":"e1","delta":{"type":"text","text":"one"}}""") +
            Frame("""{"event_type":"step.delta","event_id":"e2 +&","delta":{"type":"text","text":"two"}}""");
        var second = first +
            Frame("""{"event_type":"step.delta","event_id":"e3","delta":{"type":"arguments_delta","arguments":"{\"x\":"}}""") +
            Frame("""{"event_type":"step.delta","event_id":"e4","delta":{"type":"text","text":"three"}}""") +
            Frame("""{"event_type":"interaction.completed","interaction":{"id":"i","status":"completed","usage":{"total_tokens":20}}}""");
        var endpoint = new Endpoint(Sse(first), Sse(second));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        var processed = new HashSet<string>();
        var text = new StringBuilder();
        string? cursor = null;
        int partialArguments = 0;
        int terminals = 0;

        async Task Consume(string? checkpoint)
        {
            await foreach (var item in client.StreamBackgroundEventsAsync("i", checkpoint, processed))
            {
                if (item.Type == "step.delta")
                {
                    var delta = item.RawRepresentation.GetProperty("delta");
                    if (delta.GetProperty("type").GetString() == "text") text.Append(delta.GetProperty("text").GetString());
                    else partialArguments++;
                }
                if (item.Type == "interaction.completed")
                {
                    terminals++;
                    Assert.Equal(20, item.RawRepresentation.GetProperty("interaction").GetProperty("usage").GetProperty("total_tokens").GetInt32());
                }
                if (item.EventId is not null)
                {
                    Assert.True(processed.Add(item.EventId));
                    cursor = item.EventId;
                }
            }
        }
        await Assert.ThrowsAsync<GeminiProtocolException>(() => Consume(null));
        Assert.Equal("e2 +&", cursor);
        await Consume(cursor);
        Assert.Equal("onetwothree", text.ToString());
        Assert.Equal(1, partialArguments);
        Assert.Equal(1, terminals);
        Assert.Equal(2, endpoint.Requests.Count);
        Assert.Equal("/v1beta/interactions/i?stream=true&last_event_id=e2%20%2B%26", endpoint.Requests[1].Path);
        Assert.All(endpoint.Requests, r => Assert.Equal("GET", r.Method));
    }

    [Theory]
    [InlineData("""{"event_type":"step.delta","delta":{"type":"text","text":"a"}}""")]
    [InlineData("""{"event_type":"step.delta","event_id":"unset","delta":{"type":"text","text":"a"}}""")]
    [InlineData("""{"event_type":"interaction.created","interaction":{"id":"other"}}""")]
    public async Task RejectUnsafeResumeData(string json)
    {
        var endpoint = new Endpoint(Sse(Frame(json)));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        await Assert.ThrowsAsync<GeminiProtocolException>(async () =>
        {
            await foreach (var _ in client.StreamBackgroundEventsAsync("i")) { }
        });
        Assert.Single(endpoint.Requests);
    }

    [Fact]
    public async Task IdlessControlsAreNotCheckpointsAndDuplicateDeltasAreFiltered()
    {
        var control = Frame("""{"event_type":"step.start","index":0,"step":{"type":"model_output"}}""");
        var delta = Frame("""{"event_type":"step.delta","event_id":"e1","delta":{"type":"text","text":"x"}}""");
        var end = Frame("""{"event_type":"interaction.completed","event_id":"unset","interaction":{"id":"i","status":"completed"}}""");
        var endpoint = new Endpoint(Sse(control + delta + delta + end));
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe");
        var events = new List<GeminiBackgroundEvent>();
        await foreach (var item in client.StreamBackgroundEventsAsync("i")) events.Add(item);
        Assert.Equal(3, events.Count);
        Assert.Null(events[0].EventId);
        Assert.Equal("e1", events[1].EventId);
        Assert.Null(events[2].EventId);
    }

    [Fact]
    public async Task StatelessBackgroundRejectsBeforeRequest()
    {
        var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = http.AsGeminiInteractionLifecycleClient("gemini-probe",
            new GeminiInteractionsChatClientOptions { RequestDefaults = new GeminiInteractionsRequestOptions { Store = false } });
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            client.StartBackgroundAsync([new ChatMessage(ChatRole.User, "hello")]));
        Assert.Empty(endpoint.Requests);
    }

    [Fact]
    public void HttpOwnershipIsExplicit()
    {
        var borrowed = new Endpoint();
        using var http = Http(borrowed);
        http.AsGeminiInteractionLifecycleClient("gemini-probe").Dispose();
        Assert.False(borrowed.Disposed);
        var owned = new Endpoint();
        Http(owned).AsGeminiInteractionLifecycleClient("gemini-probe", disposeHttpClient: true).Dispose();
        Assert.True(owned.Disposed);
    }

    private static HttpClient Http(Endpoint endpoint) => new(endpoint)
        { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
    private static string Frame(string json) => "data: " + json + "\n\n";
    private static HttpResponseMessage Json(string body, HttpStatusCode status = HttpStatusCode.OK)
        => new(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    private static HttpResponseMessage Sse(string body)
        => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "text/event-stream") };

    private sealed record Captured(string Method, string Path, string? Body, string Revision);
    private sealed class Endpoint(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private readonly Queue<HttpResponseMessage> _responses = new(responses);
        public List<Captured> Requests { get; } = [];
        public bool Disposed { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Add(new Captured(request.Method.Method, request.RequestUri!.PathAndQuery,
                request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken),
                request.Headers.GetValues("Api-Revision").Single()));
            return _responses.Dequeue();
        }

        protected override void Dispose(bool disposing)
        {
            Disposed = true;
            base.Dispose(disposing);
        }
    }
}
