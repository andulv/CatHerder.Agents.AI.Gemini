using System.Net;
using System.Text;
using System.Threading.Channels;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class StreamingProgressTests
{
    private const string Sse = """
        event: interaction.created
        data: {"interaction":{"id":"secret-provider-id","status":"in_progress"}}

        event: step.start
        data: {"index":0,"step":{"type":"thought"}}

        event: step.delta
        data: {"index":0,"delta":{"type":"thought_summary","content":{"type":"text","text":"secret-reason"}}}

        event: step.stop
        data: {"index":0}

        event: step.start
        data: {"index":1,"step":{"type":"function_call","id":"c","name":"lookup","arguments":{"secret":"initial"}}}

        event: step.delta
        data: {"index":1,"delta":{"type":"arguments_delta","arguments":"{\"secret\":\"final\"}"}}

        event: step.stop
        data: {"index":1}

        event: step.stop
        data: {"index":1}

        event: step.start
        data: {"index":2,"step":{"type":"model_output"}}

        event: step.delta
        data: {"index":2,"delta":{"type":"text","text":"ok"}}

        event: step.stop
        data: {"index":2}

        event: interaction.completed
        data: {"interaction":{"id":"secret-provider-id","status":"requires_action"}}

        """;

    [Fact]
    public async Task ProgressIsOrderedSafeAndNotModelHistory()
    {
        var channel = Channel.CreateUnbounded<GeminiInteractionProgress>();
        using var http = Http();
        using var client = new GeminiInteractionsChatClient(http, "mock", new() { ProgressWriter = channel.Writer });
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "secret-prompt")]))
            updates.Add(update);
        var events = Drain(channel);
        Assert.Equal(GeminiInteractionProgressKind.RequestStarted, events[0].Kind);
        Assert.Equal(GeminiInteractionProgressKind.Completed, events[^1].Kind);
        Assert.Single(events.Select(e => e.RequestId).Distinct());
        Assert.Equal(events.OrderBy(e => e.Elapsed), events);
        var started = events.FindIndex(e => e.Kind == GeminiInteractionProgressKind.StepStarted && e.StepType == "function_call");
        var completed = events.FindIndex(e => e.Kind == GeminiInteractionProgressKind.FunctionCallCompleted);
        Assert.True(started >= 0 && completed > started);
        Assert.Single(events.Where(e => e.Kind == GeminiInteractionProgressKind.FunctionCallCompleted));
        Assert.Single(events.Where(e => e.Kind == GeminiInteractionProgressKind.FirstReasoning));
        Assert.Single(events.Where(e => e.Kind == GeminiInteractionProgressKind.FirstText));
        Assert.Single(updates.SelectMany(u => u.Contents).OfType<FunctionCallContent>());
        Assert.All(updates, u => Assert.Null(u.AdditionalProperties));
        Assert.Equal("ok", updates.ToChatResponse().Text);
        Assert.DoesNotContain("secret", System.Text.Json.JsonSerializer.Serialize(events));
    }

    [Fact]
    public async Task FullOrClosedChannelCannotBlockInference()
    {
        var channel = Channel.CreateBounded<GeminiInteractionProgress>(1);
        using var http = Http();
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions { AdditionalProperties = new() { [GeminiInteractionProgress.WriterKey] = channel.Writer } };
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var count = 0;
        await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "test")], options, timeout.Token))
        {
            count++;
            channel.Writer.TryComplete();
        }
        Assert.True(count > 0);
    }

    [Fact]
    public async Task EarlyDisposalReportsAbortedNotCompleted()
    {
        var channel = Channel.CreateUnbounded<GeminiInteractionProgress>();
        using var http = Http();
        using var client = new GeminiInteractionsChatClient(http, "mock", new() { ProgressWriter = channel.Writer });
        await using (var enumerator = client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "test")]).GetAsyncEnumerator())
            Assert.True(await enumerator.MoveNextAsync());
        var events = Drain(channel);
        Assert.Equal(GeminiInteractionProgressKind.Aborted, events[^1].Kind);
        Assert.DoesNotContain(events, e => e.Kind == GeminiInteractionProgressKind.Completed);
    }

    private static List<GeminiInteractionProgress> Drain(Channel<GeminiInteractionProgress> channel)
    {
        var list = new List<GeminiInteractionProgress>();
        while (channel.Reader.TryRead(out var item)) list.Add(item);
        return list;
    }

    private static HttpClient Http() => new(new Endpoint()) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
    private sealed class Endpoint : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            { Content = new StringContent(Sse, Encoding.UTF8, "text/event-stream") });
    }
}
