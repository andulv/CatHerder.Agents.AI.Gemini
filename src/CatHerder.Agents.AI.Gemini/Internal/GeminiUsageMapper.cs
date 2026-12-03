using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

internal static class GeminiUsageMapper
{
    public static UsageDetails? Map(JsonNode? usageNode)
    {
        if (usageNode is null)
        {
            return null;
        }

        if (usageNode is not JsonObject usageObject)
        {
            throw new GeminiProtocolException(
                "Gemini interaction usage must be a JSON object.",
                operationName: "UsageMapping",
                jsonPath: "$.usage");
        }

        var usage = new UsageDetails
        {
            InputTokenCount = GetCanonicalTokenCount(usageObject, "total_input_tokens"),
            OutputTokenCount = GetCanonicalTokenCount(usageObject, "total_output_tokens"),
            TotalTokenCount = GetCanonicalTokenCount(usageObject, "total_tokens"),
            CachedInputTokenCount = GetCanonicalTokenCount(usageObject, "total_cached_tokens"),
            ReasoningTokenCount = GetCanonicalTokenCount(usageObject, "total_thought_tokens"),
        };

        AddAdditionalCount(usage, usageObject, "total_tool_use_tokens");
        AddAdditionalCount(usage, usageObject, "initial_input_tokens");
        foreach (var property in new[] { "input_tokens_by_modality", "output_tokens_by_modality",
            "cached_tokens_by_modality", "tool_use_tokens_by_modality" })
            AddBreakdown(usage, usageObject, property, "modality", "tokens");
        AddBreakdown(usage, usageObject, "grounding_tool_count", "type", "count");

        return usage.InputTokenCount is null
            && usage.OutputTokenCount is null
            && usage.TotalTokenCount is null
            && usage.CachedInputTokenCount is null
            && usage.ReasoningTokenCount is null
            && (usage.AdditionalCounts is null || usage.AdditionalCounts.Count == 0)
                ? null
                : usage;
    }

    private static void AddAdditionalCount(UsageDetails usage, JsonObject usageObject, string property)
    {
        var count = GetCanonicalTokenCount(usageObject, property);
        if (count is null)
        {
            return;
        }

        usage.AdditionalCounts ??= [];
        usage.AdditionalCounts[property] = count.Value;
    }

    private static void AddBreakdown(UsageDetails usage, JsonObject source, string property, string nameField, string countField)
    {
        if (source[property] is null) return;
        if (source[property] is not JsonArray items)
            throw InvalidBreakdown(property);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var node in items)
        {
            if (node is not JsonObject item ||
                GeminiReplayMetadata.ReadString(item[nameField]) is not { Length: > 0 } name ||
                !seen.Add(name) || item[countField] is not JsonValue v ||
                !v.TryGetValue<long>(out var count) || count < 0)
                throw InvalidBreakdown(property);
            usage.AdditionalCounts ??= [];
            usage.AdditionalCounts[$"{property}.{name}"] = count;
            switch (property, name)
            {
                case ("input_tokens_by_modality", "text"): usage.InputTextTokenCount = count; break;
                case ("input_tokens_by_modality", "audio"): usage.InputAudioTokenCount = count; break;
                case ("output_tokens_by_modality", "text"): usage.OutputTextTokenCount = count; break;
                case ("output_tokens_by_modality", "audio"): usage.OutputAudioTokenCount = count; break;
            }
        }
    }

    private static GeminiProtocolException InvalidBreakdown(string property)
        => new("Invalid Gemini usage breakdown.", "UsageMapping", jsonPath: "$.usage." + property);

    private static long? GetCanonicalTokenCount(JsonObject usageObject, string property)
    {
        if (!usageObject.TryGetPropertyValue(property, out var value) || value is null)
        {
            return null;
        }

        try
        {
            var count = value.GetValue<long>();
            if (count < 0) throw new FormatException("Negative count.");
            return count;
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw new GeminiProtocolException(
                $"Gemini interaction usage field '{property}' must be an integer.",
                operationName: "UsageMapping",
                jsonPath: $"$.usage.{property}",
                innerException: ex);
        }
    }
}
