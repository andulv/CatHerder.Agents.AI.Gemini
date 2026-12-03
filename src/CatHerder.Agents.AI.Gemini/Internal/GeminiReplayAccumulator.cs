using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

// Only allocated for explicit client-managed history. The ordinary streaming
// path remains incremental and does not accumulate a second full transcript.
internal sealed class GeminiReplayAccumulator(string model)
{
    private readonly SortedDictionary<int, State> _steps = new();
    private sealed class State(JsonObject step)
    {
        internal JsonObject Step { get; } = step;
        internal StringBuilder? Arguments { get; set; }
        internal bool Complete { get; set; }
    }

    internal void Observe(string eventType, JsonObject? payload)
    {
        if (eventType is not ("step.start" or "step.delta" or "step.stop")) return;
        if (payload?["index"] is not JsonValue value || !value.TryGetValue<int>(out var index))
            throw Protocol("Stateless replay requires a step index.", eventType);
        if (eventType == "step.start")
        {
            if (payload["step"] is not JsonObject step ||
                !_steps.TryAdd(index, new State((JsonObject)step.DeepClone())))
                throw Protocol("Stateless replay requires one original step.start per index.", eventType);
            return;
        }
        if (!_steps.TryGetValue(index, out var state))
            throw Protocol("Stateless replay received a delta or stop without an original step.", eventType);
        if (eventType == "step.stop")
        {
            if (state.Complete) return;
            if (state.Arguments is not null)
            {
                try
                {
                    state.Step["arguments"] = JsonNode.Parse(state.Arguments.ToString()) as JsonObject
                        ?? throw Protocol("Stateless function arguments must form an object.", eventType);
                }
                catch (JsonException ex)
                {
                    throw new GeminiProtocolException("Invalid stateless function arguments.", "ReplayMapping",
                        eventType, "$.delta.arguments", innerException: ex);
                }
            }
            if (GeminiReplayMetadata.ReadString(state.Step["type"]) == "model_output")
                state.Step["content"] ??= new JsonArray();
            state.Complete = true;
            return;
        }
        if (state.Complete || payload["delta"] is not JsonObject delta)
            throw Protocol("Invalid stateless step delta.", eventType);
        if (GeminiReplayMetadata.IsEcho(state.Step)) return;
        var type = GeminiReplayMetadata.ReadString(state.Step["type"]);
        var deltaType = GeminiReplayMetadata.ReadString(delta["type"]);
        switch (type)
        {
            case "model_output" when deltaType == "text":
                AppendText(state.Step, "content", delta);
                break;
            case "model_output" when deltaType == "text_annotation_delta":
                var textBlocks = Array(state.Step, "content").OfType<JsonObject>()
                    .Where(x => GeminiReplayMetadata.ReadString(x["type"]) == "text").ToArray();
                if (textBlocks.Length != 1 || delta["annotations"] is not JsonArray annotations)
                    throw Protocol("Ambiguous stateless text annotation delta.", eventType);
                var target = Array(textBlocks[0], "annotations");
                foreach (var annotation in annotations)
                    target.Add(annotation?.DeepClone());
                break;
            case "model_output" when deltaType == "image":
                Array(state.Step, "content").Add(delta.DeepClone());
                break;
            case "thought" when deltaType == "thought_summary":
                if (delta["content"] is not JsonObject summary || delta.Any(p => p.Key is not ("type" or "content")))
                    throw Protocol("Unsupported stateless thought summary shape.", eventType);
                if (GeminiReplayMetadata.ReadString(summary["type"]) == "text")
                    AppendText(state.Step, "summary", summary);
                else throw Protocol("Unsupported stateless thought summary modality.", eventType);
                break;
            case "thought" when deltaType == "thought_signature":
                if (delta.Any(p => p.Key is not ("type" or "signature")))
                    throw Protocol("Unknown thought signature delta field.", eventType);
                Merge(state.Step, "signature", delta["signature"]);
                break;
            case "function_call" when deltaType is "arguments" or "arguments_delta":
                if (delta.Any(p => p.Key is not ("type" or "arguments" or "arguments_delta" or "partial_arguments")))
                    throw Protocol("Unknown stateless argument delta field.", eventType);
                var fragment = GeminiReplayMetadata.ReadString(delta["arguments"]) ??
                    GeminiReplayMetadata.ReadString(delta["arguments_delta"]) ??
                    GeminiReplayMetadata.ReadString(delta["partial_arguments"]);
                if (fragment is null) throw Protocol("Missing stateless argument fragment.", eventType);
                if (fragment.Length > 0) (state.Arguments ??= new StringBuilder()).Append(fragment);
                break;
            case "function_call" when deltaType == type:
                foreach (var field in delta)
                {
                    if (field.Key == "type") continue;
                    if (field.Key == "arguments")
                    {
                        state.Step["arguments"] = field.Value?.DeepClone();
                        state.Arguments = null;
                    }
                    else Merge(state.Step, field.Key, field.Value);
                }
                break;
            default:
                if (deltaType == type && (GeminiBuiltInToolBridge.IsBuiltInToolCallType(type ?? "") ||
                    GeminiBuiltInToolBridge.IsBuiltInToolResultType(type ?? "")))
                {
                    foreach (var field in delta)
                        if (field.Key != "type") Merge(state.Step, field.Key, field.Value);
                    break;
                }
                throw Protocol("Stateless replay cannot assemble this step/delta combination losslessly.", eventType);
        }
    }

    internal AdditionalPropertiesDictionary Complete()
    {
        if (_steps.Values.Any(step => !step.Complete))
            throw Protocol("Stateless replay requires all steps to be complete.", "interaction.completed");
        var originals = new JsonArray();
        foreach (var state in _steps.Values)
            originals.Add(state.Step.DeepClone());
        return GeminiReplayMetadata.Create(model, originals);
    }

    private static JsonArray Array(JsonObject step, string key)
    {
        if (step[key] is null) step[key] = new JsonArray();
        return step[key] as JsonArray ?? throw Protocol("Invalid stateless step content array.", "step.delta");
    }

    private static void AppendText(JsonObject step, string key, JsonObject delta)
    {
        var text = GeminiReplayMetadata.ReadString(delta["text"]);
        if (text is null || delta.Any(p => p.Key is not ("type" or "text")))
            throw Protocol("Unsupported stateless text delta fields.", "step.delta");
        var array = Array(step, key);
        if (array.Count > 0 && array[^1] is JsonObject previous &&
            GeminiReplayMetadata.ReadString(previous["type"]) == "text")
        {
            if (previous.Any(p => p.Key is not ("type" or "text" or "annotations")))
                throw Protocol("Cannot merge text with provider metadata losslessly.", "step.delta");
            previous["text"] = GeminiReplayMetadata.ReadString(previous["text"]) + text;
        }
        else array.Add(delta.DeepClone());
    }

    private static void Merge(JsonObject step, string key, JsonNode? value)
    {
        if (value is null)
        {
            if (step[key] is not null)
                throw Protocol("Conflicting stateless provider step fields.", "step.delta");
            step[key] = null;
            return;
        }
        var previous = step[key];
        if (previous is not null && !JsonNode.DeepEquals(previous, value) &&
            GeminiReplayMetadata.ReadString(previous) != "" &&
            previous is not JsonObject { Count: 0 } && previous is not JsonArray { Count: 0 })
            throw Protocol("Conflicting stateless provider step fields.", "step.delta");
        step[key] = value.DeepClone();
    }

    private static GeminiProtocolException Protocol(string message, string eventType)
        => new(message, "ReplayMapping", eventType, "$.step");
}
