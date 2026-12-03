using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// Extension methods for creating Gemini Interactions chat clients and Agent Framework agents.
/// </summary>
public static class GeminiInteractionsChatClientExtensions
{
    /// <summary>
    /// Creates an <see cref="IChatClient" /> over the Gemini Interactions API from an existing <see cref="HttpClient" />.
    /// </summary>
    public static IChatClient AsGeminiInteractionsChatClient(
        this HttpClient httpClient,
        string modelId,
        GeminiInteractionsChatClientOptions? options = null,
        ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        return new GeminiInteractionsChatClient(httpClient, modelId, options, logger);
    }

    /// <summary>
    /// Wraps an existing HTTP client with an explicit ownership policy.
    /// Use disposeHttpClient for a client obtained from IHttpClientFactory.
    /// </summary>
    public static IChatClient AsGeminiInteractionsChatClient(
        this HttpClient httpClient, string modelId, bool disposeHttpClient,
        GeminiInteractionsChatClientOptions? options = null, ILogger? logger = null)
        => new GeminiInteractionsChatClient(httpClient, modelId, options, logger, disposeHttpClient);

    /// <summary>
    /// Creates an <see cref="IChatClient" /> over the Gemini Interactions API using Google AI Studio API-key authentication.
    /// </summary>
    public static IChatClient CreateGeminiInteractionsChatClient(
        string apiKey,
        string modelId,
        GeminiInteractionsChatClientOptions? options = null,
        Uri? endpoint = null,
        ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        var httpClient = new HttpClient
        {
            BaseAddress = endpoint ?? new Uri("https://generativelanguage.googleapis.com/v1beta/"),
        };
        httpClient.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);

        return new GeminiInteractionsChatClient(httpClient, modelId, options, logger, disposeHttpClient: true);
    }

    /// <summary>Creates a separate lifecycle client over a configured HTTP client.</summary>
    public static IGeminiInteractionLifecycleClient AsGeminiInteractionLifecycleClient(
        this HttpClient httpClient, string modelId, GeminiInteractionsChatClientOptions? options = null,
        bool disposeHttpClient = false, ILogger? logger = null)
        => new GeminiInteractionLifecycleClient(httpClient, modelId, options, disposeHttpClient, logger);

    /// <summary>Creates an owned Developer API lifecycle client using API-key authentication.</summary>
    public static IGeminiInteractionLifecycleClient CreateGeminiInteractionLifecycleClient(
        string apiKey, string modelId, GeminiInteractionsChatClientOptions? options = null,
        Uri? endpoint = null, ILogger? logger = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var http = new HttpClient { BaseAddress = endpoint ?? new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        try
        {
            http.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);
            return new GeminiInteractionLifecycleClient(http, modelId, options, disposeHttpClient: true, logger: logger);
        }
        catch { http.Dispose(); throw; }
    }

    /// <summary>
    /// Creates an agent using the optional custom client factory. Retained as a static compatibility entry point.
    /// </summary>
    public static ChatClientAgent AsAIAgent(
        IChatClient client,
        string? instructions = null,
        string? name = null,
        string? description = null,
        IList<AITool>? tools = null,
        Func<IChatClient, IChatClient>? clientFactory = null,
        ILoggerFactory? loggerFactory = null,
        IServiceProvider? services = null)
    {
        ArgumentNullException.ThrowIfNull(client);

        return AsAIAgent(
            client,
            new ChatClientAgentOptions
            {
                Name = name,
                Description = description,
                ChatOptions = tools is null && string.IsNullOrWhiteSpace(instructions)
                    ? null
                    : new ChatOptions
                    {
                        Instructions = instructions,
                        Tools = tools,
                    },
            },
            clientFactory,
            loggerFactory,
            services);
    }

    /// <summary>
    /// Creates an agent from options. Retained as a static compatibility entry point.
    /// </summary>
    public static ChatClientAgent AsAIAgent(
        IChatClient client,
        ChatClientAgentOptions options,
        Func<IChatClient, IChatClient>? clientFactory = null,
        ILoggerFactory? loggerFactory = null,
        IServiceProvider? services = null)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);

        var chatClient = clientFactory is null ? client : clientFactory(client);
        return new ChatClientAgent(chatClient, options, loggerFactory, services);
    }

    /// <summary>
    /// Creates a Gemini-backed agent with an optional custom chat-client factory.
    /// Use the standard MAF AsAIAgent extension when no custom factory is required.
    /// </summary>
    public static ChatClientAgent AsGeminiAIAgent(
        this IChatClient client,
        string? instructions = null,
        string? name = null,
        string? description = null,
        IList<AITool>? tools = null,
        Func<IChatClient, IChatClient>? clientFactory = null,
        ILoggerFactory? loggerFactory = null,
        IServiceProvider? services = null)
        => AsAIAgent(client, instructions, name, description, tools, clientFactory, loggerFactory, services);

    /// <summary>
    /// Creates a Gemini-backed agent from options with an optional custom chat-client factory.
    /// </summary>
    public static ChatClientAgent AsGeminiAIAgent(
        this IChatClient client,
        ChatClientAgentOptions options,
        Func<IChatClient, IChatClient>? clientFactory = null,
        ILoggerFactory? loggerFactory = null,
        IServiceProvider? services = null)
        => AsAIAgent(client, options, clientFactory, loggerFactory, services);
}
