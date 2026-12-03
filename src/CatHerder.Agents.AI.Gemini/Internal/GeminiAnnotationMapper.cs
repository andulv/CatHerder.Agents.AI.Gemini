using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

internal static class GeminiAnnotationMapper
{
    internal const string Key = "gemini.interactions.annotations";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    internal static void Attach(TextContent content, JsonNode? annotations)
    {
        if (annotations is null) return;
        content.AdditionalProperties ??= new();
        content.AdditionalProperties[Key] = JsonSerializer.SerializeToElement(annotations);
        if (annotations is not JsonArray array) return;
        foreach (var node in array.OfType<JsonObject>())
        {
            if (Map(node, content.Text) is { } citation)
                (content.Annotations ??= []).Add(citation);
        }
    }

    internal static CitationAnnotation? Map(JsonObject raw, string? text)
    {
        var type = GeminiReplayMetadata.ReadString(raw["type"]);
        if (type is not ("url_citation" or "file_citation" or "place_citation")) return null;
        var url = GeminiReplayMetadata.ReadString(raw[type == "file_citation" ? "document_uri" : "url"]);
        var citation = new CitationAnnotation
        {
            Title = GeminiReplayMetadata.ReadString(raw[type == "file_citation" ? "file_name" : type == "place_citation" ? "name" : "title"]),
            Url = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http" ? uri : null,
            FileId = type == "place_citation" ? GeminiReplayMetadata.ReadString(raw["place_id"]) :
                type == "file_citation" ? GeminiReplayMetadata.ReadString(raw["document_uri"]) : null,
            AdditionalProperties = new() { [Key] = JsonSerializer.SerializeToElement(raw) },
        };
        if (text is not null && TrySpan(raw, text, out var start, out var end))
            citation.AnnotatedRegions = [new TextSpanAnnotatedRegion { StartIndex = start, EndIndex = end }];
        return citation;
    }

    internal static bool TrySpan(JsonObject raw, string text, out int start, out int end)
    {
        start = end = 0;
        if (raw["start_index"] is not JsonValue s || !s.TryGetValue<int>(out var from) ||
            raw["end_index"] is not JsonValue e || !e.TryGetValue<int>(out var to) || from < 0 || to <= from)
            return false;
        try
        {
            var bytes = StrictUtf8.GetBytes(text);
            if (to > bytes.Length) return false;
            start = StrictUtf8.GetCharCount(bytes.AsSpan(0, from));
            end = StrictUtf8.GetCharCount(bytes.AsSpan(0, to));
            return true;
        }
        catch (ArgumentException) { return false; }
    }
}
