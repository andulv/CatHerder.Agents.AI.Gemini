using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>Optional Interactions-specific request settings.</summary>
public sealed record GeminiInteractionsRequestOptions
{
    /// <summary>Key in ChatOptions.AdditionalProperties for these settings.</summary>
    public const string AdditionalPropertiesKey = "gemini.interactions";

    /// <summary>Whether to request thinking summaries. Null uses the client default.</summary>
    public bool? IncludeThinkingSummaries { get; init; }

    /// <summary>False selects client-managed history. True explicitly enables provider storage. Null preserves the provider default.</summary>
    public bool? Store { get; init; }

    /// <summary>Optional service tier: standard, priority or flex. Null preserves the default.</summary>
    public string? ServiceTier { get; init; }

    /// <summary>Opt-in inline image output settings. Null preserves ordinary chat behavior.</summary>
    public GeminiImageOutputOptions? ImageOutput { get; init; }

    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    internal static GeminiInteractionsRequestOptions Resolve(GeminiInteractionsRequestOptions? defaults,
        ChatOptions? options)
    {
        if (options?.RawRepresentationFactory is not null)
            throw new NotSupportedException("Gemini Interactions does not accept arbitrary raw request objects. Use GeminiInteractionsRequestOptions.");

        GeminiInteractionsRequestOptions? overrides = null;
        if (options?.AdditionalProperties?.TryGetValue(AdditionalPropertiesKey, out var value) == true)
        {
            try
            {
                overrides = value switch
                {
                    GeminiInteractionsRequestOptions typed => typed,
                    JsonElement { ValueKind: JsonValueKind.Object } element =>
                        element.Deserialize<GeminiInteractionsRequestOptions>(JsonOptions),
                    JsonObject obj => obj.Deserialize<GeminiInteractionsRequestOptions>(JsonOptions),
                    _ => throw new ArgumentException("The Gemini request options must be an object.", nameof(options)),
                };
            }
            catch (JsonException ex)
            {
                throw new ArgumentException("Invalid Gemini request options.", nameof(options), ex);
            }
        }

        var resolved = new GeminiInteractionsRequestOptions
        {
            IncludeThinkingSummaries = overrides?.IncludeThinkingSummaries ?? defaults?.IncludeThinkingSummaries,
            Store = overrides?.Store ?? defaults?.Store,
            ServiceTier = overrides?.ServiceTier ?? defaults?.ServiceTier,
            ImageOutput = overrides?.ImageOutput ?? defaults?.ImageOutput,
        };
        if (resolved.ServiceTier is not (null or "standard" or "priority" or "flex"))
            throw new ArgumentException("Expected service tier standard, priority or flex.", nameof(options));
        resolved.ImageOutput?.Validate();
        return resolved;
    }
}
