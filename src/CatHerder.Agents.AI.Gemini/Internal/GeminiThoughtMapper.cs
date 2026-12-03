using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

internal static class GeminiThoughtMapper
{
    public static IEnumerable<TextReasoningContent> Map(JsonObject thought, string operation, string path, string? eventType = null)
    {
        var summary = thought["summary"];
        if (summary is JsonArray blocks)
        {
            foreach (var block in blocks)
            {
                if (block is not JsonObject obj || ReadString(obj["type"]) is not (null or "text")
                    || ReadString(obj["text"]) is not { } text)
                    throw new GeminiProtocolException("Unsupported Gemini thought summary block.",
                        operationName: operation, sseEventType: eventType, jsonPath: path + ".summary[]");
                if (text.Length > 0) yield return new TextReasoningContent(text);
            }
        }
        else if (summary is not null)
        {
            if (ReadString(summary) is not { } text)
                throw new GeminiProtocolException("Gemini thought summary must contain text.",
                    operationName: operation, sseEventType: eventType, jsonPath: path + ".summary");
            if (text.Length > 0) yield return new TextReasoningContent(text);
        }

        if (ReadString(thought["signature"]) is { Length: > 0 } signature)
            yield return new TextReasoningContent(null) { ProtectedData = signature };
    }

    private static string? ReadString(JsonNode? node)
        => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;
}
