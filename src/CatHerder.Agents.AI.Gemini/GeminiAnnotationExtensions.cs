using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>Restores delayed Gemini citations after MEAI streaming aggregation.</summary>
public static class GeminiAnnotationExtensions
{
    /// <summary>Applies durable streaming annotations to the original text of an assistant message.
    /// Call after aggregation. Returns the same message. Ambiguous ranges remain in metadata only.
    /// </summary>
    public static ChatMessage ApplyGeminiAnnotations(this ChatMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (message.AdditionalProperties?.TryGetValue(GeminiAnnotationMapper.Key, out var value) != true)
            return message;
        var envelope = value switch
        {
            JsonElement e when e.ValueKind == JsonValueKind.Object => JsonNode.Parse(e.GetRawText()) as JsonObject,
            JsonObject o => o,
            _ => null,
        };
        if (envelope?["version"]?.ToJsonString() != "1" || envelope["groups"] is not JsonArray groups)
            return message;
        var blocks = message.Contents.OfType<TextContent>().ToArray();
        var allText = string.Concat(blocks.Select(b => b.Text));
        if (GeminiReplayMetadata.ReadString(envelope["text"]) != allText) return message;
        foreach (var group in groups.OfType<JsonObject>())
        {
            if (group["offset"] is not JsonValue v || !v.TryGetValue<int>(out var offset) ||
                GeminiReplayMetadata.ReadString(group["text"]) is not { } text ||
                offset < 0 || offset > allText.Length || text.Length > allText.Length - offset ||
                !allText.AsSpan(offset, text.Length).SequenceEqual(text.AsSpan()) ||
                group["annotations"] is not JsonArray annotations) continue;

            foreach (var raw in annotations.OfType<JsonObject>())
            {
                var valid = GeminiAnnotationMapper.TrySpan(raw, text, out var start, out var end);
                var cursor = 0;
                foreach (var block in blocks)
                {
                    var length = block.Text.Length;
                    var localStart = Math.Max(0, offset + start - cursor);
                    var localEnd = Math.Min(length, offset + end - cursor);
                    if ((valid && localStart < localEnd) ||
                        (!valid && offset >= cursor && offset < cursor + length))
                    {
                        var citation = GeminiAnnotationMapper.Map(raw, null);
                        if (citation is not null)
                        {
                            if (valid) citation.AnnotatedRegions = [new TextSpanAnnotatedRegion
                                { StartIndex = localStart, EndIndex = localEnd }];
                            var existing = block.Annotations?.OfType<CitationAnnotation>().Any(a =>
                                a.AdditionalProperties?.TryGetValue(GeminiAnnotationMapper.Key, out var prior) == true &&
                                prior is JsonElement p && JsonNode.DeepEquals(JsonNode.Parse(p.GetRawText()), raw) &&
                                (a.AnnotatedRegions?.FirstOrDefault() as TextSpanAnnotatedRegion)?.StartIndex ==
                                (citation.AnnotatedRegions?.FirstOrDefault() as TextSpanAnnotatedRegion)?.StartIndex &&
                                (a.AnnotatedRegions?.FirstOrDefault() as TextSpanAnnotatedRegion)?.EndIndex ==
                                (citation.AnnotatedRegions?.FirstOrDefault() as TextSpanAnnotatedRegion)?.EndIndex) == true;
                            if (!existing) (block.Annotations ??= []).Add(citation);
                        }
                    }
                    cursor += length;
                }
            }
        }
        return message;
    }
}
