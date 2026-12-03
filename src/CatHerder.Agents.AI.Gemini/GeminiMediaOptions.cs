using System.Text.Json;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>Interactions media input options. Provider model and modality limits still apply.</summary>
public static class GeminiMediaOptions
{
    /// <summary>Optional per-content resolution: low, medium, high or ultra_high.</summary>
    public const string ResolutionKey = "gemini.interactions.media_resolution";

    internal static string? Resolution(AIContent content, string type)
    {
        if (content.AdditionalProperties?.TryGetValue(ResolutionKey, out var value) != true)
            return null;
        var resolution = value switch
        {
            string s => s,
            JsonElement e when e.ValueKind == JsonValueKind.String => e.GetString(),
            _ => null,
        };
        if (resolution is not ("low" or "medium" or "high" or "ultra_high"))
            throw new ArgumentException("Unsupported Gemini media resolution.");
        if (type is not ("image" or "video" or "document"))
            throw new NotSupportedException("Gemini media resolution is only supported for image, video and document content.");
        return resolution;
    }

    internal static bool IsVideoMime(string? mime) => mime?.ToLowerInvariant() is
        "video/mp4" or "video/mpeg" or "video/quicktime" or "video/avi" or
        "video/x-flv" or "video/mpg" or "video/webm" or "video/wmv" or "video/3gpp";
}
