using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CatHerder.Agents.AI.Gemini;

internal sealed class GeminiSseEventReducer
{
    private readonly ILogger? _logger;
    private readonly bool _stateless;
    private readonly GeminiStreamingAnnotations _annotations = new();
    private readonly Dictionary<int, InFlightContent> _contentByIndex = new();
    private readonly HashSet<string> _emittedCallIds = new(StringComparer.Ordinal);

    private string? _responseId;
    private string? _messageId;
    private string? _conversationId;
    private string? _modelId;

    public bool TerminalReceived { get; private set; }

    public GeminiSseEventReducer(ILogger? logger, bool stateless = false)
    {
        _logger = logger;
        _stateless = stateless;
    }

    public IReadOnlyList<ChatResponseUpdate> Reduce(string eventType, JsonObject? payload)
    {
        var updates = new List<ChatResponseUpdate>();

        if (TerminalReceived && eventType is "step.start" or "step.delta" or "step.stop")
            throw Protocol("Gemini sent a step event after terminal completion.", eventType, "$.index");

        switch (eventType)
        {
            case "interaction.created":
            case "interaction.in_progress":
                CaptureInteractionMetadata(RequireObject(RequirePayload(payload, eventType), "interaction", eventType, "$.interaction"));
                break;

            case "interaction.status_update":
                HandleStatusUpdate(payload);
                break;

            case "step.start":
                HandleStepStart(payload, updates);
                break;

            case "step.delta":
                HandleStepDelta(payload, updates);
                break;

            case "step.stop":
                HandleStepStop(payload, updates);
                break;

            case "interaction.completed":
            case "interaction.requires_action":
                HandleInteractionCompleted(payload, updates, eventType);
                break;

            case "interaction.failed":
            case "interaction.cancelled":
            case "interaction.canceled":
                throw GeminiInteractionsChatClient.CreateInteractionFailure(
                    RequirePayload(payload, eventType)["interaction"] as JsonObject ?? payload!,
                    eventType["interaction.".Length..]);

            case "error":
                throw GeminiInteractionsChatClient.CreateInteractionFailure(RequirePayload(payload, eventType), "error");

            case "done":
                break;

            default:
                if (eventType.StartsWith("interaction.", StringComparison.Ordinal) &&
                    payload is not null && !ContainsOutput(payload))
                {
                    _logger?.LogWarning("Ignoring unknown Gemini lifecycle event {EventType}.", eventType);
                    break;
                }

                throw Protocol($"Unsupported Gemini SSE event '{eventType}'.", eventType, "event");
        }

        return updates;
    }

    private static bool ContainsOutput(JsonNode? node)
        => node switch
        {
            JsonObject obj => obj.Any(p => p.Key is "step" or "steps" or "delta" or "content" or "error" or "output"
                || ContainsOutput(p.Value)),
            JsonArray array => array.Any(ContainsOutput),
            _ => false,
        };

    private void CaptureInteractionMetadata(JsonObject? interaction)
    {
        var interactionId = OptionalString(interaction, "id", "interaction.created", "$.interaction.id");
        if (!string.IsNullOrWhiteSpace(interactionId))
        {
            _responseId = interactionId;
            _conversationId = _stateless ? null : interactionId;
            _messageId ??= interactionId;
        }

        var modelId = OptionalString(interaction, "model", "interaction.created", "$.interaction.model");
        if (!string.IsNullOrWhiteSpace(modelId))
        {
            _modelId = modelId;
        }

    }

    private void HandleStatusUpdate(JsonObject? payload)
    {
        payload = RequirePayload(payload, "interaction.status_update");
        var status = RequireString(payload, "status", "interaction.status_update", "$.status");
        if (payload["error"] is not null || status.ToLowerInvariant() is "error" or "failed" or "cancelled" or "canceled")
            throw GeminiInteractionsChatClient.CreateInteractionFailure(payload, status);
        if (status.ToLowerInvariant() is "created" or "in_progress" or "pending" or "queued") return;
        if (GeminiInteractionsChatClient.MapFinishReason(status) is null)
            throw Protocol($"Unknown Gemini interaction status '{status}'.", "interaction.status_update", "$.status");
        // The terminal event carries the final usage and flushes in-flight steps.
    }

    private void HandleStepStart(JsonObject? payload, List<ChatResponseUpdate> updates)
    {
        payload = RequirePayload(payload, "step.start");
        var index = RequireIndex(payload, "step.start");

        var step = RequireObject(payload, "step", "step.start", "$.step");
        var type = RequireString(step, "type", "step.start", "$.step.type");
        if (!IsSupportedStepType(type))
        {
            throw Protocol($"Unsupported Gemini SSE step type '{type}'.", "step.start", "$.step.type");
        }

        if (_contentByIndex.ContainsKey(index))
            throw Protocol("Gemini repeated a step.start index.", "step.start", "$.index");

        if (type is "user_input" or "function_result")
        {
            _contentByIndex[index] = new InFlightContent(type);
            return;
        }

        var content = new InFlightContent(type)
        {
            Id = OptionalString(step, "id", "step.start", "$.step.id"),
            Name = OptionalString(step, "name", "step.start", "$.step.name"),
            CallId = OptionalString(step, "call_id", "step.start", "$.step.call_id"),
            Arguments = step["arguments"]?.DeepClone(),
            Payload = (JsonObject)step.DeepClone(),
        };
        _contentByIndex[index] = content;

        if (type == "model_output")
        {
            if (step["content"] is not null and not JsonArray)
                throw Protocol("Gemini model_output content must be an array.", "step.start", "$.step.content");
            EmitModelOutputContent(index, step["content"] as JsonArray, updates);
        }
        else if (type == "thought")
        {
            EmitThoughtSummary(step, updates);
        }

        // Both local and hosted tool steps may receive data in later deltas.
        // Only expose executable calls once the step is complete.
    }

    private void HandleStepDelta(JsonObject? payload, List<ChatResponseUpdate> updates)
    {
        payload = RequirePayload(payload, "step.delta");
        var index = RequireIndex(payload, "step.delta");

        var delta = RequireObject(payload, "delta", "step.delta", "$.delta");

        var deltaType = RequireString(delta, "type", "step.delta", "$.delta.type");

        if (_contentByIndex.TryGetValue(index, out var existing))
        {
            if (existing.Completed)
                throw Protocol("Gemini sent a delta after step.stop.", "step.delta", "$.index");
            if (existing.Type is "user_input" or "function_result") return;
            if (existing.Type == "function_call" && deltaType is not ("arguments" or "arguments_delta" or "function_call"))
                throw Protocol("Unexpected delta type for a function call.", "step.delta", "$.delta.type");
            if (existing.Type != "function_call" && deltaType is "arguments" or "arguments_delta" or "function_call")
                throw Protocol("Function call delta does not match its step.", "step.delta", "$.delta.type");
        }

        switch (deltaType)
        {
            case "text":
                var content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                var text = OptionalString(delta, "text", "step.delta", "$.delta.text")
                    ?? throw Protocol("Gemini SSE text delta must contain a string.", "step.delta", "$.delta.text");
                _annotations.Text(index, text, delta["annotations"]);
                if (!string.IsNullOrEmpty(text))
                {
                    updates.Add(CreateTextUpdate(text));
                }

                break;

            case "text_annotation_delta":
                _annotations.Late(index, delta["annotations"]);
                break;

            case "arguments":
                content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                content.Type = "function_call";
                AppendArgumentsDelta(content, delta, "step.delta");

                break;

            case "arguments_delta":
                content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                content.Type = "function_call";
                AppendArgumentsDelta(content, delta, "step.delta");

                break;

            case "thought_signature":
                content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                content.Type = "thought";
                var signature = OptionalString(delta, "signature", "step.delta", "$.delta.signature");
                if (!string.IsNullOrWhiteSpace(signature))
                {
                    content.Signature = signature;
                    updates.Add(CreateContentsUpdate([new TextReasoningContent(null) { ProtectedData = signature }]));
                }
                break;

            case "thought_summary":
                content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                content.Type = "thought";
                var summary = OptionalString(delta["content"] as JsonObject, "text", "step.delta", "$.delta.content.text")
                    ?? OptionalString(delta, "text", "step.delta", "$.delta.text");
                if (summary is null)
                {
                    throw Protocol("Gemini SSE thought_summary delta must contain summary text.", "step.delta", "$.delta.text");
                }

                if (!string.IsNullOrEmpty(summary))
                {
                    updates.Add(CreateContentsUpdate([new TextReasoningContent(summary)]));
                }

                break;

            case "function_call":
                content = GetOrCreateContent(index, deltaType);
                MergePayload(content, delta);
                content.Type = "function_call";
                content.Id = CheckIdentity(content.Id, OptionalString(delta, "id", "step.delta", "$.delta.id"), "id");
                content.Name = CheckIdentity(content.Name, OptionalString(delta, "name", "step.delta", "$.delta.name"), "name");
                if (delta["arguments"] is not null)
                {
                    // A full snapshot replaces earlier fragments. Subsequent
                    // arguments_delta events start a new streamed JSON value.
                    content.Arguments = delta["arguments"]?.DeepClone();
                    content.ArgumentsJsonBuilder = null;
                }
                break;

            case "image":
                _annotations.Break();
                updates.Add(CreateContentsUpdate([
                    GeminiImageContentMapper.Map(
                        delta,
                        nameof(GeminiInteractionsChatClient.GetStreamingResponseAsync),
                        "$.delta",
                        sseEventType: "step.delta"),
                ]));
                break;

            default:
                if (GeminiBuiltInToolBridge.IsBuiltInToolCallType(deltaType))
                {
                    content = GetOrCreateContent(index, deltaType);
                    MergePayload(content, delta);
                    content.Type = deltaType;
                    content.Id = OptionalString(delta, "id", "step.delta", "$.delta.id") ?? content.Id;
                    break;
                }

                if (GeminiBuiltInToolBridge.IsBuiltInToolResultType(deltaType))
                {
                    content = GetOrCreateContent(index, deltaType);
                    MergePayload(content, delta);
                    content.Type = deltaType;
                    content.CallId = OptionalString(delta, "call_id", "step.delta", "$.delta.call_id") ?? content.CallId;
                    break;
                }

                throw Protocol($"Unsupported Gemini SSE delta type '{deltaType}'.", "step.delta", "$.delta.type");
        }
    }

    private void HandleStepStop(JsonObject? payload, List<ChatResponseUpdate> updates)
    {
        payload = RequirePayload(payload, "step.stop");
        var index = RequireIndex(payload, "step.stop");

        if (_contentByIndex.TryGetValue(index, out var content))
        {
            CompleteStep(content, updates);
        }
    }

    private void HandleInteractionCompleted(JsonObject? payload, List<ChatResponseUpdate> updates, string eventType)
    {
        payload = RequirePayload(payload, eventType);
        var interaction = RequireObject(payload, "interaction", eventType, "$.interaction");
        GeminiInteractionsChatClient.ValidateTerminalStatus(interaction,
            nameof(GeminiInteractionsChatClient.GetStreamingResponseAsync), eventType: eventType);
        if (TerminalReceived) return;
        CaptureInteractionMetadata(interaction);

        var usage = GeminiUsageMapper.Map(interaction["usage"]);
        var status = OptionalString(interaction, "status", eventType, "$.interaction.status");
        var finishReason = GeminiInteractionsChatClient.MapFinishReason(status);

        foreach (var entry in _contentByIndex.OrderBy(entry => entry.Key))
        {
            // A length/content-filter termination may leave an unfinished call.
            // Never expose that call as executable; completed steps remain intact.
            if (entry.Value.Type == "function_call" && !entry.Value.Completed)
            {
                if (finishReason == ChatFinishReason.Length || finishReason == ChatFinishReason.ContentFilter)
                    continue;
                // A requires_action terminal is an authoritative completion fallback
                // for compatible streams that omit step.stop. Other terminal states
                // must not turn an unfinished call into an executable call.
                if (finishReason != ChatFinishReason.ToolCalls)
                    throw Protocol("Gemini terminated with an unfinished function call.", eventType, "$.interaction.status");
            }
            CompleteStep(entry.Value, updates);
        }

        var contents = usage is null
            ? []
            : new List<AIContent> { new UsageContent(usage) };
        var update = CreateContentsUpdate(contents);
        update.FinishReason = finishReason;
        if (_annotations.Complete() is { } metadata)
            update.AdditionalProperties = new() { [GeminiAnnotationMapper.Key] = metadata };
        updates.Add(update);
        TerminalReceived = true;
    }

    private void CompleteStep(InFlightContent content, List<ChatResponseUpdate> updates)
    {
        if (content.Completed) return;
        EmitFunctionCallIfReady(content, updates, requireComplete: true);
        EmitBuiltInToolCallIfReady(content, updates);
        EmitBuiltInToolResultIfReady(content, updates);
        content.Completed = true;
    }

    private static string? CheckIdentity(string? current, string? next, string field)
    {
        if (next is null) return current;
        if (string.IsNullOrWhiteSpace(next) || (current is not null && current != next))
            throw Protocol($"Gemini changed a streamed function call {field}.", "step.delta", $"$.delta.{field}");
        return next;
    }

    private InFlightContent GetOrCreateContent(int index, string type)
    {
        if (_contentByIndex.TryGetValue(index, out var content))
        {
            return content;
        }

        content = new InFlightContent(type);
        _contentByIndex[index] = content;
        return content;
    }

    private void EmitFunctionCallIfReady(InFlightContent content, List<ChatResponseUpdate> updates, bool requireComplete)
    {
        if (content.FunctionCallEmitted || content.Type != "function_call")
        {
            return;
        }

        var arguments = GetFunctionArguments(content, requireComplete);
        if (string.IsNullOrWhiteSpace(content.Id) || string.IsNullOrWhiteSpace(content.Name) || arguments is null)
        {
            if (requireComplete)
            {
                var missing = string.IsNullOrWhiteSpace(content.Id)
                    ? "id"
                    : string.IsNullOrWhiteSpace(content.Name)
                        ? "name"
                        : "arguments";
                throw Protocol($"Gemini streamed function_call ended without required '{missing}'.", "step.stop", $"$.delta.{missing}");
            }

            return;
        }

        if (arguments is not JsonObject)
        {
            throw Protocol("Gemini streamed function_call arguments must be a JSON object.", "step.stop", "$.delta.arguments");
        }

        if (!_emittedCallIds.Add(content.Id))
            throw Protocol("Gemini returned a duplicate local function call ID.", "step.stop", "$.delta.id");

        var argumentsJson = arguments.ToJsonString();
        var functionCall = FunctionCallContent.CreateFromParsedArguments(
            argumentsJson,
            content.Id,
            content.Name,
            static json => JsonSerializer.Deserialize<Dictionary<string, object?>>(json));

        updates.Add(CreateContentsUpdate([functionCall]));
        content.FunctionCallEmitted = true;
    }

    private JsonNode? GetFunctionArguments(InFlightContent content, bool requireComplete)
    {
        if (content.ArgumentsJsonBuilder is not { Length: > 0 } && content.Arguments is not null)
        {
            return content.Arguments;
        }

        if (content.ArgumentsJsonBuilder is not { Length: > 0 })
        {
            return null;
        }

        try
        {
            content.Arguments = JsonNode.Parse(content.ArgumentsJsonBuilder.ToString());
            return content.Arguments;
        }
        catch (JsonException ex)
        {
            if (requireComplete)
            {
                throw Protocol("Gemini streamed function-call arguments were not valid JSON.", "step.stop", "$.delta.arguments", ex);
            }

            _logger?.LogDebug(ex, "Ignoring incomplete Gemini streamed function-call arguments.");
            return null;
        }
    }

    private static void AppendArgumentsDelta(InFlightContent content, JsonObject delta, string eventType)
    {
        var argumentsDelta = TryGetString(delta, "partial_arguments")
            ?? TryGetString(delta, "arguments_delta")
            ?? TryGetString(delta, "arguments");
        if (argumentsDelta is null)
        {
            throw Protocol("Gemini SSE arguments delta must contain argument text.", eventType, "$.delta.partial_arguments");
        }

        if (argumentsDelta.Length == 0) return;
        content.Arguments = null;
        content.ArgumentsJsonBuilder ??= new StringBuilder();
        content.ArgumentsJsonBuilder.Append(argumentsDelta);
    }

    private void EmitBuiltInToolCallIfReady(InFlightContent content, List<ChatResponseUpdate> updates)
    {
        if (content.FunctionCallEmitted
            || content.Payload is null
            || !GeminiBuiltInToolBridge.IsBuiltInToolCallType(content.Type))
        {
            return;
        }

        updates.Add(CreateContentsUpdate([GeminiBuiltInToolBridge.CreateToolCall(content.Payload)]));
        content.FunctionCallEmitted = true;
    }

    private void EmitBuiltInToolResultIfReady(InFlightContent content, List<ChatResponseUpdate> updates)
    {
        if (content.FunctionResultEmitted
            || content.Payload is null
            || !GeminiBuiltInToolBridge.IsBuiltInToolResultType(content.Type))
        {
            return;
        }

        updates.Add(CreateContentsUpdate([GeminiBuiltInToolBridge.CreateToolResult(content.Payload)]));
        content.FunctionResultEmitted = true;
    }

    private void EmitModelOutputContent(int index, JsonArray? contentBlocks, List<ChatResponseUpdate> updates)
    {
        if (contentBlocks is null)
        {
            return;
        }

        foreach (var node in contentBlocks)
        {
            if (node is not JsonObject contentBlock)
                throw Protocol("Gemini model_output block must be an object.", "step.start", "$.step.content[]");
            var type = RequireString(contentBlock, "type", "step.start", "$.step.content[].type");
            if (type == "text")
            {
                var text = OptionalString(contentBlock, "text", "step.start", "$.step.content[].text")
                    ?? throw Protocol("Gemini text block must contain text.", "step.start", "$.step.content[].text");
                _annotations.Text(index, text, contentBlock["annotations"], newBlock: true);
                if (!string.IsNullOrEmpty(text))
                {
                    updates.Add(CreateTextUpdate(text));
                }

                continue;
            }

            _annotations.Break();
            if (type == "thought")
            {
                EmitThoughtSummary(contentBlock, updates);
                continue;
            }

            if (type == "image")
            {
                updates.Add(CreateContentsUpdate([
                    GeminiImageContentMapper.Map(
                        contentBlock,
                        nameof(GeminiInteractionsChatClient.GetStreamingResponseAsync),
                        "$.step.content[]",
                        sseEventType: "step.start"),
                ]));
                continue;
            }

            if (GeminiBuiltInToolBridge.IsBuiltInToolCallType(type))
            {
                updates.Add(CreateContentsUpdate([GeminiBuiltInToolBridge.CreateToolCall(contentBlock)]));
                continue;
            }

            if (GeminiBuiltInToolBridge.IsBuiltInToolResultType(type))
            {
                updates.Add(CreateContentsUpdate([GeminiBuiltInToolBridge.CreateToolResult(contentBlock)]));
                continue;
            }

            if (type == "function_call")
            {
                var call = new InFlightContent(type)
                {
                    Id = RequireString(contentBlock, "id", "step.start", "$.step.content[].id"),
                    Name = RequireString(contentBlock, "name", "step.start", "$.step.content[].name"),
                    Arguments = contentBlock["arguments"]?.DeepClone(),
                };
                EmitFunctionCallIfReady(call, updates, requireComplete: true);
                continue;
            }

            throw Protocol($"Unsupported Gemini model output '{type}'.", "step.start", "$.step.content[].type");
        }
    }

    private void EmitThoughtSummary(JsonObject thought, List<ChatResponseUpdate> updates)
    {
        foreach (var reasoning in GeminiThoughtMapper.Map(thought,
            nameof(GeminiInteractionsChatClient.GetStreamingResponseAsync), "$.step", "step.start"))
            updates.Add(CreateContentsUpdate([reasoning]));
    }

    private ChatResponseUpdate CreateTextUpdate(string text)
    {
        return CreateUpdate(new ChatResponseUpdate(ChatRole.Assistant, text));
    }

    private ChatResponseUpdate CreateContentsUpdate(IList<AIContent> contents)
    {
        return CreateUpdate(new ChatResponseUpdate(ChatRole.Assistant, contents));
    }

    private ChatResponseUpdate CreateUpdate(ChatResponseUpdate update)
    {
        update.ResponseId = _responseId;
        update.MessageId = _messageId ??= _responseId ?? Guid.NewGuid().ToString("N");
        update.ConversationId = _conversationId;
        update.ModelId = _modelId;
        return update;
    }

    private static int RequireIndex(JsonObject payload, string eventType)
    {
        var node = payload["index"];
        if (node is null)
        {
            throw Protocol("Gemini SSE event is missing required index.", eventType, "$.index");
        }

        try
        {
            return node.GetValue<int>();
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw Protocol("Gemini SSE event index must be an integer.", eventType, "$.index", ex);
        }
    }

    private static string? TryGetString(JsonObject jsonObject, string propertyName)
    {
        try
        {
            return jsonObject[propertyName]?.GetValue<string>();
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static JsonObject RequirePayload(JsonObject? payload, string eventType)
        => payload ?? throw Protocol("Gemini SSE event must contain a JSON payload.", eventType, "$");

    private static JsonObject RequireObject(JsonObject payload, string propertyName, string eventType, string jsonPath)
    {
        if (payload[propertyName] is JsonObject value)
        {
            return value;
        }

        throw Protocol($"Gemini SSE event field '{propertyName}' must be a JSON object.", eventType, jsonPath);
    }

    private static string RequireString(JsonObject payload, string propertyName, string eventType, string jsonPath)
    {
        var value = OptionalString(payload, propertyName, eventType, jsonPath);
        if (!string.IsNullOrWhiteSpace(value))
        {
            return value;
        }

        throw Protocol($"Gemini SSE event field '{propertyName}' must be a non-empty string.", eventType, jsonPath);
    }

    private static string? OptionalString(JsonObject? payload, string propertyName, string eventType, string jsonPath)
    {
        if (payload is null || !payload.TryGetPropertyValue(propertyName, out var node) || node is null)
        {
            return null;
        }

        try
        {
            return node.GetValue<string>();
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw Protocol($"Gemini SSE event field '{propertyName}' must be a string.", eventType, jsonPath, ex);
        }
    }

    private static bool IsSupportedStepType(string type)
        => type is "model_output" or "thought" or "function_call" or "user_input" or "function_result"
            || GeminiBuiltInToolBridge.IsBuiltInToolCallType(type)
            || GeminiBuiltInToolBridge.IsBuiltInToolResultType(type);

    private static GeminiProtocolException Protocol(string message, string eventType, string jsonPath, Exception? innerException = null)
        => new(
            message,
            operationName: nameof(GeminiInteractionsChatClient.GetStreamingResponseAsync),
            sseEventType: eventType,
            jsonPath: jsonPath,
            responseId: null,
            modelId: null,
            innerException: innerException);

    private static void MergePayload(InFlightContent content, JsonObject delta)
    {
        content.Payload ??= [];

        foreach (var property in delta)
        {
            content.Payload[property.Key] = property.Value?.DeepClone();
        }
    }


    private sealed class InFlightContent
    {
        public InFlightContent(string type)
        {
            Type = type;
        }

        public string Type { get; set; }

        public string? Id { get; set; }

        public string? Name { get; set; }

        public string? CallId { get; set; }

        public JsonNode? Arguments { get; set; }

        public StringBuilder? ArgumentsJsonBuilder { get; set; }

        public JsonObject? Payload { get; set; }

        public string? Signature { get; set; }

        public bool Completed { get; set; }

        public bool FunctionCallEmitted { get; set; }

        public bool FunctionResultEmitted { get; set; }
    }
}
