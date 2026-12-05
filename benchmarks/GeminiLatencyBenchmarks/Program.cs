using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using CatHerder.Agents.AI.Gemini;
using Google.GenAI;
using Google.GenAI.Types;
using Microsoft.Extensions.AI;

if (args.Contains("--long-context")) return await LongContextBenchmark.RunAsync(args);
if (args.Contains("--matrix")) return await TransportMatrix.RunAsync(args);

if (args.Contains("--help"))
{
    Console.WriteLine("Usage: GeminiLatencyBenchmarks [--live] [--repeat 1..5] [--scenario text|tool|media|all]");
    Console.WriteLine("Non-streaming six-path comparison: --matrix --help");
    Console.WriteLine("Large-context conversation benchmark: --long-context --help");
    return 0;
}
var live = args.Contains("--live");
var repeatIndex = Array.IndexOf(args, "--repeat");
var repeat = repeatIndex < 0 ? 3 : int.Parse(args[repeatIndex + 1]);
if (repeat is < 1 or > 5) throw new ArgumentOutOfRangeException(nameof(repeat));
var scenarioIndex = Array.IndexOf(args, "--scenario");
var scenario = scenarioIndex < 0 ? "all" : args[scenarioIndex + 1];
if (scenario is not ("all" or "text" or "tool" or "media")) throw new ArgumentException("Unknown scenario.");
var scenarios = scenario == "all" ? new[] { "text", "tool", "media" } : [scenario];
var key = live ? System.Environment.GetEnvironmentVariable("GOOGLE_API_KEY") : "not-a-real-key";
var model = live ? System.Environment.GetEnvironmentVariable("GEMINI_INTERACTIONS_MODEL") : "gemini-probe";
if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model))
    throw new InvalidOperationException("Live benchmark requires GOOGLE_API_KEY and GEMINI_INTERACTIONS_MODEL.");
var results = new List<Sample>();
foreach (var name in scenarios)
{
    for (var i = 0; i < repeat; i++)
    {
        // Alternate adapter order to reduce systematic warm-up bias.
        foreach (var adapter in i % 2 == 0 ? new[] { "interactions", "generate-content" } : ["generate-content", "interactions"])
        {
            try
            {
                var result = await RunAsync(adapter, name, model, key, live, i + 1);
                results.Add(result);
                Console.WriteLine(JsonSerializer.Serialize(result));
            }
            catch (Exception ex)
            {
                // Do not print raw provider errors; these can contain request data.
                Console.WriteLine(JsonSerializer.Serialize(new { type = "failure", adapter, scenario = name, run = i + 1, error = ex.GetType().Name }));
                if (!live) throw;
            }
        }
    }
}
foreach (var group in results.GroupBy(s => (s.Adapter, s.Scenario)))
{
    var values = group.Select(s => s.TotalMs).Order().ToArray();
    var median = values.Length % 2 == 1 ? values[values.Length / 2] :
        (values[values.Length / 2 - 1] + values[values.Length / 2]) / 2;
    Console.WriteLine(JsonSerializer.Serialize(new
    {
        type = "summary", group.Key.Adapter, group.Key.Scenario, live,
        successful = values.Length, requested = repeat, medianMs = median, minMs = values[0], maxMs = values[^1],
    }));
}
return results.Count == scenarios.Length * repeat * 2 && results.All(r => r.Correct) ? 0 : 1;

static async Task<Sample> RunAsync(string adapter, string scenario, string model, string key, bool live, int run)
{
    var progress = Channel.CreateBounded<GeminiInteractionProgress>(1024);
    using var fake = live ? null : new FixtureEndpoint(adapter, scenario);
    using var http = fake is null ? null : new HttpClient(fake, disposeHandler: false)
    { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
    var defaults = new GeminiInteractionsChatClientOptions { ProgressWriter = progress.Writer };
    using var sdk = adapter == "generate-content" ? new Client(vertexAI: false, apiKey: key,
        clientOptions: http is null ? null : new ClientOptions { HttpClientFactory = () => http }) : null;
    using var raw = adapter == "interactions"
        ? http is null
            ? GeminiInteractionsChatClientExtensions.CreateGeminiInteractionsChatClient(key, model, defaults)
            : http.AsGeminiInteractionsChatClient(model, defaults)
        : sdk!.AsGeminiGenerateContentChatClient(model);
    using var counted = new CountingClient(raw);
    using FunctionInvokingChatClient? invoker = scenario == "tool"
        ? adapter == "interactions" ? new GeminiFunctionInvokingChatClient(counted) : new FunctionInvokingChatClient(counted)
        : null;
    IChatClient client = invoker ?? (IChatClient)counted;
    var clock = new Stopwatch();
    var toolCalls = 0;
    double? toolStart = null, toolEnd = null;
    var tool = AIFunctionFactory.Create(async () =>
    {
        toolCalls++;
        toolStart = clock.Elapsed.TotalMilliseconds;
        await Task.Delay(25);
        toolEnd = clock.Elapsed.TotalMilliseconds;
        return "violet-42";
    }, name: "lookup", description: "Returns the synthetic test value.");
    var options = new ChatOptions { MaxOutputTokens = 512 };
    if (scenario == "tool") options.Tools = [tool];
    var prompt = scenario == "tool"
        ? "Call lookup exactly once, then reply with only its value."
        : "Reply with exactly: violet-42";
    var contents = new List<AIContent> { new TextContent(prompt) };
    if (scenario == "media")
    {
        // Small valid PNG in live mode; a larger synthetic wire payload offline.
        var data = live ? Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAwMCAO+aR3sAAAAASUVORK5CYII=")
            : new byte[64 * 1024];
        contents.Add(new DataContent(data, "image/png"));
    }
    var updates = new List<ChatResponseUpdate>();
    var times = new List<double>();
    double? firstText = null, firstReason = null, firstCall = null;
    using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
    var allocationStart = GC.GetTotalAllocatedBytes(false);
    clock.Start();
    counted.Clock = clock;
    await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, contents)], options, timeout.Token))
    {
        var ms = clock.Elapsed.TotalMilliseconds;
        times.Add(ms);
        updates.Add(update);
        if (firstText is null && update.Contents.OfType<TextContent>().Any(t => t.Text.Length > 0)) firstText = ms;
        if (firstReason is null && update.Contents.OfType<TextReasoningContent>().Any(t => t.Text?.Length > 0)) firstReason = ms;
        if (firstCall is null && update.Contents.OfType<FunctionCallContent>().Any()) firstCall = ms;
    }
    clock.Stop();
    var allocated = GC.GetTotalAllocatedBytes(false) - allocationStart;
    var response = updates.ToChatResponse();
    var events = new List<GeminiInteractionProgress>();
    while (progress.Reader.TryRead(out var item)) events.Add(item);
    var firstRequest = events.FirstOrDefault()?.RequestId;
    double? Progress(GeminiInteractionProgressKind kind) =>
        events.FirstOrDefault(e => e.RequestId == firstRequest && e.Kind == kind)?.Elapsed.TotalMilliseconds;
    var correct = response.Text.Trim().Equals("violet-42", StringComparison.OrdinalIgnoreCase)
        && toolCalls == (scenario == "tool" ? 1 : 0);
    if (!live)
    {
        if (!correct || counted.Starts.Count != (scenario == "tool" ? 2 : 1) ||
            firstText is null || firstText < 10 || (scenario == "tool" && (firstCall is null || toolStart is null)))
            throw new InvalidOperationException("Synthetic benchmark did not satisfy the fixture.");
        if (adapter == "interactions" && !(Progress(GeminiInteractionProgressKind.ResponseHeaders) <=
            Progress(GeminiInteractionProgressKind.FirstEvent)))
            throw new InvalidOperationException("Invalid progress ordering.");
    }
    return new Sample(adapter, scenario, model, live, run, correct,
        clock.Elapsed.TotalMilliseconds, firstText, firstReason, firstCall,
        Progress(GeminiInteractionProgressKind.ResponseHeaders) ?? fake?.FirstHeadersMs,
        Progress(GeminiInteractionProgressKind.FirstEvent),
        Progress(GeminiInteractionProgressKind.Terminal),
        times.Count > 1 ? times.Zip(times.Skip(1), (a, b) => b - a).Max() : null,
        counted.Starts.Count, toolCalls, toolStart, toolEnd,
        toolEnd is not null && counted.Starts.Count > 1 ? counted.Starts[1] - toolEnd : null,
        response.Usage?.InputTokenCount, response.Usage?.OutputTokenCount, response.Usage?.CachedInputTokenCount,
        allocated, fake?.RequestBytes, updates.Count);
}

internal sealed record Sample(string Adapter, string Scenario, string Model, bool Live, int Run, bool Correct,
    double TotalMs, double? FirstTextMs, double? FirstReasoningMs, double? FirstCompleteCallMs,
    double? FirstHeadersMs, double? FirstSseEventMs, double? FirstTerminalMs, double? MaximumInterUpdateGapMs,
    int ModelRequests, int ToolCalls, double? ToolStartMs, double? ToolEndMs, double? ToolLoopOverheadMs,
    long? InputTokens, long? OutputTokens, long? CachedTokens, long AllocatedBytes, long? RequestBytes, int Updates);

internal sealed class CountingClient(IChatClient inner) : DelegatingChatClient(inner)
{
    public Stopwatch Clock { get; set; } = new();
    public List<double> Starts { get; } = [];
    public override IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        Starts.Add(Clock.Elapsed.TotalMilliseconds);
        return base.GetStreamingResponseAsync(messages, options, cancellationToken);
    }
}

internal sealed class FixtureEndpoint(string adapter, string scenario) : HttpMessageHandler
{
    private int _requests;
    public long RequestBytes { get; private set; }
    public double? FirstHeadersMs { get; private set; }
    private readonly Stopwatch _clock = new();

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (_requests == 0) _clock.Start();
        var first = ++_requests == 1;
        var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
        RequestBytes += bytes.Length;
        await Task.Delay(15, ct);
        FirstHeadersMs ??= _clock.Elapsed.TotalMilliseconds;
        var tool = scenario == "tool" && first;
        string[] frames;
        if (adapter == "interactions")
        {
            frames = tool ? [
                Event("interaction.created", """{"interaction":{"id":"i1","status":"in_progress"}}"""),
                Event("step.start", """{"index":0,"step":{"type":"function_call","id":"c1","name":"lookup","arguments":{}}}"""),
                Event("step.delta", """{"index":0,"delta":{"type":"arguments_delta","arguments":"{}"}}"""),
                Event("step.stop", """{"index":0}"""),
                Event("interaction.completed", """{"interaction":{"id":"i1","status":"requires_action","usage":{"total_input_tokens":10,"total_output_tokens":2}}}"""),
            ] : [
                Event("interaction.created", """{"interaction":{"id":"i2","status":"in_progress"}}"""),
                Event("step.start", """{"index":0,"step":{"type":"thought"}}"""),
                Event("step.delta", """{"index":0,"delta":{"type":"thought_summary","content":{"type":"text","text":"think"}}}"""),
                Event("step.stop", """{"index":0}"""),
                Event("step.start", """{"index":1,"step":{"type":"model_output"}}"""),
                Event("step.delta", """{"index":1,"delta":{"type":"text","text":"violet-"}}"""),
                Event("step.delta", """{"index":1,"delta":{"type":"text","text":"42"}}"""),
                Event("step.stop", """{"index":1}"""),
                Event("interaction.completed", """{"interaction":{"id":"i2","status":"completed","usage":{"total_input_tokens":10,"total_output_tokens":3,"total_cached_tokens":2}}}"""),
            ];
        }
        else
        {
            frames = tool ? [
                Data("""{"responseId":"g1","candidates":[{"index":0,"content":{"role":"model","parts":[{"functionCall":{"name":"lookup","args":{}}}]}}]}"""),
                Data("""{"responseId":"g1","candidates":[{"index":0,"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":10,"candidatesTokenCount":2}}"""),
            ] : [
                Data("""{"responseId":"g2","candidates":[{"index":0,"content":{"role":"model","parts":[{"thought":true,"text":"think"}]}}]}"""),
                Data("""{"responseId":"g2","candidates":[{"index":0,"content":{"role":"model","parts":[{"text":"violet-"}]}}]}"""),
                Data("""{"responseId":"g2","candidates":[{"index":0,"content":{"role":"model","parts":[{"text":"42"}]},"finishReason":"STOP"}],"usageMetadata":{"promptTokenCount":10,"candidatesTokenCount":3,"cachedContentTokenCount":2}}"""),
            ];
        }
        var content = new StreamContent(new DelayedFrames(frames));
        content.Headers.ContentType = new("text/event-stream");
        return new(HttpStatusCode.OK) { Content = content };
    }

    private static string Event(string type, string data) => $"event: {type}\ndata: {data}\n\n";
    private static string Data(string data) => $"data: {data}\n\n";
}

internal sealed class DelayedFrames(string[] frames) : Stream
{
    private readonly byte[][] _frames = frames.Select(Encoding.UTF8.GetBytes).ToArray();
    private int _frame, _offset;
    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();
    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken ct = default)
    {
        if (_frame >= _frames.Length || buffer.Length == 0) return 0;
        if (_offset == 0) await Task.Delay(12, ct);
        var current = _frames[_frame];
        var count = Math.Min(Math.Min(buffer.Length, 17), current.Length - _offset);
        current.AsMemory(_offset, count).CopyTo(buffer);
        _offset += count;
        if (_offset == current.Length) { _frame++; _offset = 0; }
        return count;
    }
    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken ct)
        => ReadAsync(buffer.AsMemory(offset, count), ct).AsTask();
    public override int Read(byte[] buffer, int offset, int count)
        => ReadAsync(buffer.AsMemory(offset, count)).AsTask().GetAwaiter().GetResult();
    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
}
