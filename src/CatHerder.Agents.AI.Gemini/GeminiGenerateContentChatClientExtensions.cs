using Google.GenAI;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// Supplemental official Google.GenAI GenerateContent adapters. These do not use the Interactions API.
/// </summary>
public static class GeminiGenerateContentChatClientExtensions
{
    /// <summary>
    /// Creates a Google Developer API chat client using the official GenerateContent adapter.
    /// Disposing the returned adapter disposes the SDK client.
    /// </summary>
    public static IChatClient CreateGeminiGenerateContentChatClient(string apiKey, string modelId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var sdk = new Client(vertexAI: false, apiKey: apiKey);
        try
        {
            return sdk.AsGeminiGenerateContentChatClient(modelId, disposeClient: true);
        }
        catch
        {
            sdk.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Wraps an existing SDK client, including caller-configured Vertex clients.
    /// By default the caller retains ownership. Set <paramref name="disposeClient"/> to transfer ownership.
    /// </summary>
    public static IChatClient AsGeminiGenerateContentChatClient(this Client client, string modelId, bool disposeClient = false)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        var inner = client.AsIChatClient(modelId);
        return disposeClient ? new OwnedChatClient(inner, client) : inner;
    }

    /// <summary>
    /// Wraps an SDK Models client. The caller retains ownership of the parent SDK client.
    /// </summary>
    public static IChatClient AsGeminiGenerateContentChatClient(this Models models, string modelId)
    {
        ArgumentNullException.ThrowIfNull(models);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);
        return models.AsIChatClient(modelId);
    }

    private sealed class OwnedChatClient(IChatClient inner, Client owner) : DelegatingChatClient(inner)
    {
        private Client? _owner = owner;

        protected override void Dispose(bool disposing)
        {
            try
            {
                base.Dispose(disposing);
            }
            finally
            {
                if (disposing) Interlocked.Exchange(ref _owner, null)?.Dispose();
            }
        }
    }
}
