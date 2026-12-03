using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Xunit.Abstractions;

namespace CatHerder.Agents.AI.Gemini.IntegrationTests;

// Each test requires explicit opt-in in addition to the normal live credentials.
public sealed class ConsumerCapabilityLiveTests(ITestOutputHelper output)
{
    [ConsumerCapabilityFact("GEMINI_LIVE_SERVICE_TIER")]
    public async Task RequestedServiceTierIsReported()
    {
        var tier = Environment.GetEnvironmentVariable("GEMINI_LIVE_SERVICE_TIER")!;
        using var client = LiveGeminiConfiguration.Current.CreateChatClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(2));
        var response = await client.GetResponseAsync([new ChatMessage(ChatRole.User, "Say OK.")],
            Options(new() { Store = false, ServiceTier = tier, IncludeThinkingSummaries = false }, 256), timeout.Token);
        Assert.False(string.IsNullOrWhiteSpace(response.Text));
        var raw = Assert.IsType<JsonObject>(response.RawRepresentation);
        Assert.Equal(tier, raw["service_tier"]?.GetValue<string>());
    }

    [ConsumerCapabilityFact("GEMINI_LIVE_CACHE_PROBE")]
    public async Task RepeatedStablePrefixReportsCacheUsage()
    {
        using var client = LiveGeminiConfiguration.Current.CreateChatClient();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var instructions = string.Join("\n", Enumerable.Range(0, 1000)
            .Select(i => $"Synthetic catalogue entry {i:D4}: sample component and inspection code ABC-{i:D4}."));
        var options = Options(new() { Store = false, IncludeThinkingSummaries = false }, 256);
        options.Instructions = instructions;
        for (var i = 0; i < 2; i++)
        {
            var response = await client.GetResponseAsync(
                [new ChatMessage(ChatRole.User, $"Reply OK for inspection {i}.")], options, timeout.Token);
            Assert.False(string.IsNullOrWhiteSpace(response.Text));
            Assert.NotNull(response.Usage);
            output.WriteLine($"Request {i + 1}: input={response.Usage.InputTokenCount?.ToString() ?? "unknown"}, cached={response.Usage.CachedInputTokenCount?.ToString() ?? "unknown"}");
        }
        // A hit is not guaranteed. Record observations rather than assert a discount.
    }

    [ConsumerCapabilityFact("GEMINI_LIVE_IMAGE_MODEL")]
    public async Task StreamImageAndEditWithImageInput()
    {
        var config = LiveGeminiConfiguration.Current;
        using var client = GeminiInteractionsChatClientExtensions.CreateGeminiInteractionsChatClient(
            config.ApiKey, Environment.GetEnvironmentVariable("GEMINI_LIVE_IMAGE_MODEL")!, endpoint: config.Endpoint);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var updates = new List<ChatResponseUpdate>();
        await foreach (var update in client.GetStreamingResponseAsync(
            [new ChatMessage(ChatRole.User, "Generate a simple illustration of one red circle and a short caption.")],
            Options(new() { Store = false, ImageOutput = new() { IncludeText = true, MimeType = "image/png", ImageSize = "1K" } }),
            timeout.Token))
            updates.Add(update);
        var image = updates.SelectMany(update => update.Contents).OfType<DataContent>().LastOrDefault();
        Assert.NotNull(image);
        Assert.StartsWith("image/", image.MediaType);
        Assert.True(image.Data.Length > 0);

        var edit = await client.GetResponseAsync(
            [new ChatMessage(ChatRole.User, [new TextContent("Change the red circle to blue."), image])],
            Options(new() { Store = false, ImageOutput = new() { MimeType = "image/png", ImageSize = "1K" } }), timeout.Token);
        var edited = edit.Messages.SelectMany(message => message.Contents).OfType<DataContent>().LastOrDefault();
        Assert.NotNull(edited);
        Assert.StartsWith("image/", edited.MediaType);
        Assert.True(edited.Data.Length > 0);
    }

    [ConsumerCapabilityFact("GEMINI_LIVE_BACKGROUND_PROBE")]
    public async Task CompletedBackgroundSnapshotMapsToMeai()
    {
        var config = LiveGeminiConfiguration.Current;
        using var client = GeminiInteractionsChatClientExtensions.CreateGeminiInteractionLifecycleClient(
            config.ApiKey, config.ModelId, endpoint: config.Endpoint);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var started = await client.StartBackgroundAsync([new ChatMessage(ChatRole.User, "Reply with the word violet.")],
            new ChatOptions { MaxOutputTokens = 256 }, timeout.Token);
        try
        {
            var final = await client.WaitAsync(started.Id, TimeSpan.FromSeconds(3), TimeSpan.FromMinutes(2), timeout.Token);
            Assert.Equal("completed", final.Status);
            var response = final.ToChatResponse();
            Assert.Equal(started.Id, response.ConversationId);
            Assert.Contains("violet", response.Text, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(30));
            await client.DeleteAsync(started.Id, cleanup.Token);
        }
    }

    private static ChatOptions Options(GeminiInteractionsRequestOptions provider, int? maxOutputTokens = null)
        => new()
        {
            MaxOutputTokens = maxOutputTokens,
            AdditionalProperties = new()
            {
                [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] = provider,
            },
        };
}

public sealed class ConsumerCapabilityFactAttribute : FactAttribute
{
    public ConsumerCapabilityFactAttribute(string setting)
    {
        if (!LiveGeminiConfiguration.Current.HasRequiredSettings ||
            string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(setting)))
            Skip = $"Set the live credentials/model and {setting} to enable this opt-in probe.";
    }
}
