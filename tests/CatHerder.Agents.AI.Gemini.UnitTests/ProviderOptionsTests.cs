using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using System.Diagnostics;

namespace CatHerder.Agents.AI.Gemini.UnitTests;

public sealed class ProviderOptionsTests
{
    [Theory]
    [InlineData(null, null, "auto")]
    [InlineData(false, null, "none")]
    [InlineData(false, true, "auto")]
    [InlineData(true, false, "none")]
    public async Task ThinkingSummaryDefaultsAndOverrides(bool? defaults, bool? request, string expected)
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock", new()
        {
            RequestDefaults = new() { IncludeThinkingSummaries = defaults }
        });
        var options = new ChatOptions { Temperature = 0.5f };
        if (request is not null)
            options.AdditionalProperties = new() { [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                new GeminiInteractionsRequestOptions { IncludeThinkingSummaries = request } };
        // Persisted AdditionalProperties values become JSON, not CLR records.
        options = JsonSerializer.Deserialize<ChatOptions>(
            JsonSerializer.Serialize(options, AIJsonUtilities.DefaultOptions), AIJsonUtilities.DefaultOptions)!;
        await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options);
        var config = JsonNode.Parse(endpoint.Body!)!["generation_config"]!;
        Assert.Equal(expected, config["thinking_summaries"]!.GetValue<string>());
        Assert.Equal(0.5f, config["temperature"]!.GetValue<float>());
    }

    [Theory]
    [InlineData("""{"includeThinkingSummaries":"no"}""")]
    [InlineData("""{"unknown":true}""")]
    [InlineData("""{"model":"other"}""")]
    [InlineData("true")]
    public async Task InvalidProviderOptionsFailBeforeHttp(string json)
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions
        {
            AdditionalProperties = new() { [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                JsonDocument.Parse(json).RootElement.Clone() },
        };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options));
        Assert.Null(endpoint.Body);
    }

    [Fact]
    public async Task ArbitraryRawFactoryIsRejected()
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        await Assert.ThrowsAsync<NotSupportedException>(() => client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "test")], new ChatOptions { RawRepresentationFactory = _ => new object() }));
        Assert.Null(endpoint.Body);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task HttpErrorsExposeSameMetadata(bool streaming)
    {
        using var endpoint = new Endpoint(HttpStatusCode.ServiceUnavailable,
            """{"error":{"code":503,"status":"UNAVAILABLE","message":"temporary"}}""");
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var error = await Assert.ThrowsAnyAsync<GeminiApiException>(async () =>
        {
            if (streaming)
            {
                await foreach (var _ in client.GetStreamingResponseAsync([new ChatMessage(ChatRole.User, "test")])) { }
            }
            else await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")]);
        });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.Equal("503", error.ProviderCode);
        Assert.Equal("UNAVAILABLE", error.ProviderStatus);
        Assert.Contains("temporary", error.ResponseBody);
        Assert.Equal(streaming, error is GeminiSseNegotiationException);
    }

    [Fact]
    public async Task RawResponseAndServiceAreAvailable()
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        Assert.Same(client, client.GetService(typeof(GeminiInteractionsChatClient)));
        Assert.Null(client.GetService(typeof(GeminiInteractionsChatClient), "other"));
        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")]);
        Assert.Equal("i", Assert.IsType<JsonObject>(response.RawRepresentation)["id"]!.GetValue<string>());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitTransportOwnership(bool owned)
    {
        using var endpoint = new Endpoint();
        using var http = new HttpClient(endpoint) { BaseAddress = new Uri("https://example.invalid/v1beta/") };
        var client = http.AsGeminiInteractionsChatClient("mock", disposeHttpClient: owned);
        client.Dispose();
        Assert.Equal(owned, endpoint.Disposed);
    }

    [Fact]
    public async Task StandardDiAndOpenTelemetryPipeline()
    {
        using var endpoint = new Endpoint();
        var source = "Gemini.Plan073." + Guid.NewGuid().ToString("N");
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = s => s.Name == source,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = a => spans.Add(a),
        };
        ActivitySource.AddActivityListener(listener);
        var services = new ServiceCollection();
        services.AddChatClient(_ => new HttpClient(endpoint)
            {
                BaseAddress = new Uri("https://example.invalid/v1beta/")
            }.AsGeminiInteractionsChatClient("mock", disposeHttpClient: true))
            .UseOpenTelemetry(sourceName: source);
        using (var provider = services.BuildServiceProvider())
        {
            var chat = provider.GetRequiredService<IChatClient>();
            Assert.IsType<GeminiInteractionsChatClient>(chat.GetService(typeof(GeminiInteractionsChatClient)));
            Assert.Equal("ok", (await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "test")])).Text);
            Assert.NotEmpty(spans);
            Assert.False(endpoint.Disposed);
        }
        Assert.True(endpoint.Disposed);
    }

    [Fact]
    public async Task FactoryPooledHandlerRemainsUsableAfterAdapterDisposal()
    {
        using var endpoint = new Endpoint();
        var services = new ServiceCollection();
        services.AddHttpClient("gemini", http =>
            http.BaseAddress = new Uri("https://example.invalid/v1beta/"))
            .ConfigurePrimaryHttpMessageHandler(() => endpoint);
        using var provider = services.BuildServiceProvider();
        var factory = provider.GetRequiredService<IHttpClientFactory>();
        using (var chat = factory.CreateClient("gemini").AsGeminiInteractionsChatClient("mock", disposeHttpClient: true))
            Assert.Equal("ok", (await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "one")])).Text);
        Assert.False(endpoint.Disposed);
        using var second = factory.CreateClient("gemini").AsGeminiInteractionsChatClient("mock", disposeHttpClient: true);
        Assert.Equal("ok", (await second.GetResponseAsync([new ChatMessage(ChatRole.User, "two")])).Text);
    }

    [Theory]
    [InlineData(null, null, null)]
    [InlineData("priority", null, "priority")]
    [InlineData("priority", "flex", "flex")]
    [InlineData(null, "standard", "standard")]
    public async Task ServiceTierDefaultsAndOverrides(string? defaults, string? requested, string? expected)
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock", new()
        {
            RequestDefaults = new() { ServiceTier = defaults },
        });
        var options = new ChatOptions { AdditionalProperties = new()
        {
            [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                new GeminiInteractionsRequestOptions { ServiceTier = requested },
        } };
        options = JsonSerializer.Deserialize<ChatOptions>(
            JsonSerializer.Serialize(options, AIJsonUtilities.DefaultOptions), AIJsonUtilities.DefaultOptions)!;
        await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options);
        var body = JsonNode.Parse(endpoint.Body!)!.AsObject();
        Assert.Equal(expected, body["service_tier"]?.GetValue<string>());
        if (expected is null) Assert.False(body.ContainsKey("service_tier"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ImageOutputRequestAndResponse(bool includeText)
    {
        using var endpoint = new Endpoint(response:
            """{"id":"i","status":"completed","steps":[{"type":"model_output","content":[{"type":"image","mime_type":"image/png","data":"AQID"}]}]}""");
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions { AdditionalProperties = new()
        {
            [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                new GeminiInteractionsRequestOptions { ImageOutput = new()
                {
                    IncludeText = includeText, MimeType = "image/png", AspectRatio = "16:9", ImageSize = "1K",
                } },
        } };
        options = JsonSerializer.Deserialize<ChatOptions>(
            JsonSerializer.Serialize(options, AIJsonUtilities.DefaultOptions), AIJsonUtilities.DefaultOptions)!;
        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options);
        var format = JsonNode.Parse(endpoint.Body!)!["response_format"]!;
        if (includeText)
        {
            Assert.Equal("text", format[0]!["type"]!.GetValue<string>());
            format = format[1]!;
        }
        Assert.Equal("image", format["type"]!.GetValue<string>());
        Assert.Equal("image/png", format["mime_type"]!.GetValue<string>());
        Assert.Equal("16:9", format["aspect_ratio"]!.GetValue<string>());
        Assert.Equal("1K", format["image_size"]!.GetValue<string>());
        Assert.Single(response.Messages.SelectMany(m => m.Contents).OfType<DataContent>());
    }

    [Theory]
    [InlineData("""{"serviceTier":"invalid"}""")]
    [InlineData("""{"imageOutput":{"imageSize":"8K"}}""")]
    [InlineData("""{"imageOutput":{"unknown":true}}""")]
    public async Task InvalidNewOptionsFailBeforeHttp(string json)
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions { AdditionalProperties = new()
        {
            [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] = JsonDocument.Parse(json).RootElement.Clone(),
        } };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options));
        Assert.Null(endpoint.Body);
    }

    [Fact]
    public void CompletedSnapshotMapsToStandardResponse()
    {
        using var doc = JsonDocument.Parse("""
            {"id":"i","status":"completed","model":"mock","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}],"usage":{"total_input_tokens":100,"total_cached_tokens":80}}
            """);
        var snapshot = new GeminiInteractionSnapshot("i", "completed", "mock", null, doc.RootElement.Clone());
        var response = snapshot.ToChatResponse();
        Assert.Equal("ok", response.Text);
        Assert.Equal("i", response.ResponseId);
        Assert.Equal("i", response.ConversationId);
        Assert.Equal(80L, response.Usage!.CachedInputTokenCount);
        Assert.Throws<InvalidOperationException>(() => (snapshot with { Status = "in_progress" }).ToChatResponse());
        Assert.Throws<GeminiProtocolException>(() => (snapshot with { Id = "other" }).ToChatResponse());
    }

    [Fact]
    public void CompletedSnapshotCannotExposeHistoricalLocalCalls()
    {
        using var doc = JsonDocument.Parse("""
            {"id":"i","status":"completed","steps":[{"type":"function_call","id":"c","name":"lookup","arguments":{}},{"type":"function_result","call_id":"c","result":"old"},{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}
            """);
        var snapshot = new GeminiInteractionSnapshot("i", "completed", "mock", null, doc.RootElement.Clone());
        Assert.Throws<NotSupportedException>(() => snapshot.ToChatResponse());
    }

    [Fact]
    public async Task StructuredJsonAndImageOutputConflictBeforeHttp()
    {
        using var endpoint = new Endpoint();
        using var http = Http(endpoint);
        using var client = new GeminiInteractionsChatClient(http, "mock");
        var options = new ChatOptions
        {
            ResponseFormat = ChatResponseFormat.Json,
            AdditionalProperties = new()
            {
                [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
                    new GeminiInteractionsRequestOptions { ImageOutput = new() },
            },
        };
        await Assert.ThrowsAsync<ArgumentException>(() =>
            client.GetResponseAsync([new ChatMessage(ChatRole.User, "test")], options));
        Assert.Null(endpoint.Body);
    }

    private static HttpClient Http(HttpMessageHandler handler)
        => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://example.invalid/v1beta/") };

    private sealed class Endpoint(HttpStatusCode status = HttpStatusCode.OK,
        string response = """{"id":"i","status":"completed","steps":[{"type":"model_output","content":[{"type":"text","text":"ok"}]}]}""") : HttpMessageHandler
    {
        public string? Body { get; private set; }
        public bool Disposed { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Body = await request.Content!.ReadAsStringAsync(ct);
            return new(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) Disposed = true;
            base.Dispose(disposing);
        }
    }
}
