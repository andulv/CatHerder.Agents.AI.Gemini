using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

// Hosted tool activity is observational, not a local function invocation.
// Use MEAI's built-in types so persisted conversations need no custom registration.
internal static class GeminiBuiltInToolBridge
{
    public static bool IsBuiltInToolCallType(string? type)
        => IsBuiltInToolType(type, "_call");

    public static bool IsBuiltInToolResultType(string? type)
        => IsBuiltInToolType(type, "_result");

    public static ToolCallContent CreateToolCall(JsonObject payload)
    {
        var toolName = GetToolName(GetRequiredString(payload, "type"), "_call");
        var callId = GetRequiredString(payload, "id");
        var arguments = payload["arguments"] as JsonObject;
        ToolCallContent content = toolName switch
        {
            "google_search" => new WebSearchToolCallContent(callId)
            {
                Queries = arguments?["queries"] is JsonArray queries
                    ? queries.Select(ReadString).OfType<string>().ToList() : null,
            },
            "code_execution" => new CodeInterpreterToolCallContent(callId)
            {
                Inputs = ReadString(arguments?["code"]) is { } code
                    ? [new DataContent(Encoding.UTF8.GetBytes(code),
                        ReadString(arguments?["language"]) is null or "python" or "PYTHON"
                            ? "text/x-python" : "text/x-source-code")]
                    : null,
            },
            _ => new ToolCallContent(callId),
        };
        SetMetadata(content, toolName, payload);
        return content;
    }

    public static ToolResultContent CreateToolResult(JsonObject payload)
    {
        var toolName = GetToolName(GetRequiredString(payload, "type"), "_result");
        var callId = GetRequiredString(payload, "call_id");
        if (!HasResultValue(payload))
            throw new InvalidOperationException($"Gemini built-in tool result '{toolName}' has no result payload.");

        var isError = payload["is_error"] is JsonValue flag && flag.TryGetValue<bool>(out var value) && value;
        var result = payload["result"];
        ToolResultContent content = toolName switch
        {
            "google_search" => new WebSearchToolResultContent(callId)
            {
                Outputs = isError ? [CreateError(result, payload)] : MapSearchOutputs(result),
            },
            "code_execution" => new CodeInterpreterToolResultContent(callId)
            {
                Outputs = isError ? [CreateError(result, payload)]
                    : result is null ? [] : [new TextContent(ReadString(result) ?? result.ToJsonString())],
            },
            _ => new ToolResultContent(callId),
        };
        SetMetadata(content, toolName, payload);
        return content;
    }

    private static List<AIContent> MapSearchOutputs(JsonNode? result)
    {
        var outputs = new List<AIContent>();
        if (result is not JsonArray sources)
        {
            if (result is not null) outputs.Add(new TextContent(ReadString(result) ?? result.ToJsonString()));
            return outputs;
        }

        foreach (var source in sources)
        {
            if (source is JsonObject record &&
                Uri.TryCreate(ReadString(record["url"]), UriKind.Absolute, out var uri) &&
                uri.Scheme is "http" or "https")
            {
                var item = new UriContent(uri, "text/html");
                if (ReadString(record["title"]) is { } title)
                    item.AdditionalProperties = new AdditionalPropertiesDictionary { ["title"] = title };
                outputs.Add(item);
            }
            else if (source is not null)
            {
                // Preserve an unfamiliar source without interpreting it as a URI.
                outputs.Add(new TextContent(ReadString(source) ?? source.ToJsonString()));
            }
        }

        return outputs;
    }

    private static ErrorContent CreateError(JsonNode? result, JsonObject payload)
        => new(ReadString(result) ?? result?.ToJsonString() ?? ReadString(payload["error"]) ?? "Gemini hosted tool failed.")
        {
            Details = payload.ToJsonString(),
        };

    private static void SetMetadata(AIContent content, string name, JsonObject payload)
    {
        content.RawRepresentation = payload.DeepClone();
        var properties = new AdditionalPropertiesDictionary
        {
            ["name"] = name,
            ["tool_type"] = name,
        };
        foreach (var entry in payload)
        {
            if (entry.Key is "type" or "id" or "call_id" or "signature" or "name" or "tool_type") continue;
            // JsonElement is a durable JSON value after AIJsonUtilities round trips.
            properties[entry.Key] = entry.Value is null ? null : JsonSerializer.SerializeToElement(entry.Value);
        }
        content.AdditionalProperties = properties;
    }

    public static bool HasResultValue(JsonObject payload)
        => payload.Any(p => p.Key is not ("type" or "id" or "call_id" or "signature") && p.Value is not null);

    private static string? ReadString(JsonNode? node)
        => node is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static string GetToolName(string type, string suffix)
    {
        if (!IsBuiltInToolType(type, suffix))
            throw new InvalidOperationException($"Unsupported Gemini built-in tool type '{type}'.");
        return type[..^suffix.Length];
    }

    // Keep the existing forward-compatible suffix rule until Plan 066.
    private static bool IsBuiltInToolType(string? type, string suffix)
        => !string.IsNullOrWhiteSpace(type) && type.Length > suffix.Length
            && type.EndsWith(suffix, StringComparison.Ordinal) && type != $"function{suffix}";

    private static string GetRequiredString(JsonObject payload, string propertyName)
    {
        var value = ReadString(payload[propertyName]);
        if (!string.IsNullOrWhiteSpace(value)) return value;
        throw new InvalidOperationException($"Gemini built-in tool payload is missing required '{propertyName}'.");
    }
}
