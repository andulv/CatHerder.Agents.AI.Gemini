using System.Diagnostics.CodeAnalysis;
using Google.GenAI;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// Supplemental Google Developer API hosted-file adapters. Use the returned Google Files resource name and MIME type as hosted-file user input in Interactions.
/// </summary>
[Experimental("MEAI001")]
public static class GeminiHostedFileClientExtensions
{
    /// <summary>
    /// Creates the official Google hosted-file adapter. Disposing it disposes the SDK client.
    /// Hosted Files are supported by the Developer API, not Vertex.
    /// </summary>
    public static IHostedFileClient CreateGeminiHostedFileClient(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        var sdk = new Client(vertexAI: false, apiKey: apiKey);
        try
        {
            return sdk.AsGeminiHostedFileClient(disposeClient: true);
        }
        catch
        {
            sdk.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Wraps a Developer API SDK client. The caller retains ownership unless
    /// <paramref name="disposeClient"/> is true.
    /// </summary>
    public static IHostedFileClient AsGeminiHostedFileClient(this Client client, bool disposeClient = false)
    {
        ArgumentNullException.ThrowIfNull(client);
        var inner = client.AsIHostedFileClient();
        return disposeClient ? new OwnedFileClient(inner, client) : inner;
    }

    /// <summary>
    /// Wraps the SDK Files client. The caller retains ownership of the parent SDK client.
    /// </summary>
    public static IHostedFileClient AsGeminiHostedFileClient(this Files files)
    {
        ArgumentNullException.ThrowIfNull(files);
        return files.AsIHostedFileClient();
    }

    private sealed class OwnedFileClient(IHostedFileClient inner, Client owner) : DelegatingHostedFileClient(inner)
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
