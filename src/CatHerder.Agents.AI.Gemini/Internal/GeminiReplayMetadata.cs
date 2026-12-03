using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

internal static class GeminiReplayMetadata
{
    internal const string Key = "gemini.interactions.replay";
    private const string Revision = "2026-05-20";

    internal static AdditionalPropertiesDictionary Create(string model, JsonArray steps)
    {
        var originals = new JsonArray();
        foreach (var node in steps)
        {
            if (node is not JsonObject step)
                throw new GeminiProtocolException("Invalid Gemini replay step.", "ReplayMapping", jsonPath: "$.steps");
            if (IsEcho(step)) continue;
            Validate(step, response: true);
            originals.Add(step.DeepClone());
        }
        return new()
        {
            [Key] = JsonSerializer.SerializeToElement(new JsonObject
            {
                ["version"] = 1, ["revision"] = Revision, ["model"] = model, ["steps"] = originals,
            }),
        };
    }

    internal static IReadOnlyList<JsonObject> Read(ChatMessage message, string model)
    {
        if (message.AdditionalProperties?.TryGetValue(Key, out var value) != true)
            throw new ArgumentException("Stateless Gemini history requires original assistant replay metadata.");
        var envelope = value switch
        {
            JsonElement { ValueKind: JsonValueKind.Object } element => JsonNode.Parse(element.GetRawText()) as JsonObject,
            JsonObject obj => obj,
            _ => null,
        };
        if (envelope is null || envelope["version"]?.ToJsonString() != "1" ||
            ReadString(envelope["revision"]) != Revision || ReadString(envelope["model"]) != model ||
            envelope["steps"] is not JsonArray steps)
            throw new ArgumentException("Invalid or incompatible Gemini assistant replay metadata.");

        var originals = new List<JsonObject>();
        foreach (var node in steps)
        {
            if (node is not JsonObject step || IsEcho(step))
                throw new ArgumentException("Gemini replay metadata must contain model-generated steps only.");
            Validate(step, response: false);
            originals.Add((JsonObject)step.DeepClone());
        }

        // Do not execute an edited or substituted tool call from stale raw history.
        var rawCalls = originals.SelectMany(LocalCalls).ToArray();
        var calls = message.Contents.OfType<FunctionCallContent>().ToArray();
        if (calls.Length != rawCalls.Length || calls.Where((call, i) =>
            call.CallId != rawCalls[i].Id || call.Name != rawCalls[i].Name ||
            !JsonNode.DeepEquals(JsonSerializer.SerializeToNode(call.Arguments), rawCalls[i].Arguments)).Any())
            throw new ArgumentException("Assistant function-call content does not match Gemini replay metadata.");
        return originals;
    }

    internal static IEnumerable<(string Id, string Name, JsonObject Arguments)> LocalCalls(JsonObject step)
    {
        if (ReadString(step["type"]) == "function_call")
            yield return (ReadString(step["id"])!, ReadString(step["name"])!, (JsonObject)step["arguments"]!);
        else if (ReadString(step["type"]) == "model_output" && step["content"] is JsonArray content)
        {
            foreach (var block in content.OfType<JsonObject>())
                if (ReadString(block["type"]) == "function_call")
                    yield return (ReadString(block["id"])!, ReadString(block["name"])!, (JsonObject)block["arguments"]!);
        }
    }

    internal static bool IsEcho(JsonObject step) => ReadString(step["type"]) is "user_input" or "function_result";
    internal static string? ReadString(JsonNode? node)
        => node is JsonValue v && v.TryGetValue<string>(out var text) ? text : null;

    private static void Validate(JsonObject step, bool response)
    {
        var type = ReadString(step["type"]);
        var valid = type switch
        {
            "thought" => !string.IsNullOrWhiteSpace(ReadString(step["signature"])),
            "model_output" => step["content"] is JsonArray blocks && blocks.All(block =>
                block is JsonObject obj && (ReadString(obj["type"]) switch
                {
                    "text" => ReadString(obj["text"]) is not null,
                    "image" => ReadString(obj["data"]) is not null && ReadString(obj["mime_type"]) is not null,
                    "function_call" => ValidCall(obj),
                    "thought" => !string.IsNullOrWhiteSpace(ReadString(obj["signature"])),
                    var t when GeminiBuiltInToolBridge.IsBuiltInToolCallType(t ?? "") =>
                        !string.IsNullOrWhiteSpace(ReadString(obj["id"])),
                    var t when GeminiBuiltInToolBridge.IsBuiltInToolResultType(t ?? "") =>
                        !string.IsNullOrWhiteSpace(ReadString(obj["call_id"])),
                    _ => false,
                })),
            "function_call" => ValidCall(step),
            var t when GeminiBuiltInToolBridge.IsBuiltInToolCallType(t ?? "") =>
                !string.IsNullOrWhiteSpace(ReadString(step["id"])),
            var t when GeminiBuiltInToolBridge.IsBuiltInToolResultType(t ?? "") =>
                !string.IsNullOrWhiteSpace(ReadString(step["call_id"])),
            _ => false,
        };
        if (!valid)
        {
            if (response) throw new GeminiProtocolException("Gemini model step cannot be replayed losslessly.", "ReplayMapping", jsonPath: "$.steps");
            throw new ArgumentException("Gemini replay metadata contains an invalid or unsupported model step.");
        }
    }

    private static bool ValidCall(JsonObject step)
        => !string.IsNullOrWhiteSpace(ReadString(step["id"])) &&
           !string.IsNullOrWhiteSpace(ReadString(step["name"])) &&
           step["arguments"] is JsonObject;
}
