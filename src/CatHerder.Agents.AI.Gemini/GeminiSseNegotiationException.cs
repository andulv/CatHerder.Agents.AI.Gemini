using System.Net;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// Provider-specific exception for failures before a Gemini SSE stream is established.
/// </summary>
public sealed class GeminiSseNegotiationException : GeminiApiException
{
    /// <summary>
    /// Initializes a new instance of the <see cref="GeminiSseNegotiationException" /> class.
    /// </summary>
    public GeminiSseNegotiationException(
        string message,
        HttpStatusCode? statusCode = null,
        Exception? innerException = null)
        : base(message, statusCode, null, null, null, innerException)
    {
    }

    internal GeminiSseNegotiationException(string message, HttpStatusCode statusCode,
        string? providerCode, string? providerStatus, string? responseBody)
        : base(message, statusCode, providerCode, providerStatus, responseBody)
    {
    }
}
