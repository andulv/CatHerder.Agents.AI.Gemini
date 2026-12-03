using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Microsoft.Extensions.AI;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>Non-executable, transient observations from an Interactions streaming request.</summary>
public enum GeminiInteractionProgressKind
{
    /// <summary>Request construction begins.</summary>
    RequestStarted,
    /// <summary>HTTP response headers arrived.</summary>
    ResponseHeaders,
    /// <summary>First parsed SSE frame arrived.</summary>
    FirstEvent,
    /// <summary>The provider accepted the interaction.</summary>
    InteractionAccepted,
    /// <summary>A model step began.</summary>
    StepStarted,
    /// <summary>A model step completed.</summary>
    StepCompleted,
    /// <summary>First reasoning content was emitted.</summary>
    FirstReasoning,
    /// <summary>First nonempty answer text was emitted.</summary>
    FirstText,
    /// <summary>A complete local function call was emitted.</summary>
    FunctionCallCompleted,
    /// <summary>A hosted tool call or result was emitted.</summary>
    HostedToolCompleted,
    /// <summary>A terminal response update was emitted.</summary>
    Terminal,
    /// <summary>The consumer finished enumerating a successful stream.</summary>
    Completed,
    /// <summary>The stream failed, was cancelled, or was abandoned before completion.</summary>
    Aborted,
}

/// <summary>A safe progress observation. Does not contain prompt, argument, result or signature data.</summary>
/// <param name="RequestId">Locally generated ID, independent of the provider interaction ID.</param>
/// <param name="Kind">The observed event.</param>
/// <param name="Elapsed">Monotonic elapsed time since this streaming request began.</param>
/// <param name="StepIndex">Optional provider step index.</param>
/// <param name="StepType">Optional supported provider step type.</param>
public sealed record GeminiInteractionProgress(Guid RequestId, GeminiInteractionProgressKind Kind,
    TimeSpan Elapsed, int? StepIndex = null, string? StepType = null)
{
    /// <summary>
    /// Optional transient ChatOptions.AdditionalProperties key. Value must be a
    /// ChannelWriter of GeminiInteractionProgress, not a persisted JSON value.
    /// </summary>
    public const string WriterKey = "gemini.interactions.progress";
}

internal sealed class GeminiProgressReporter(ChannelWriter<GeminiInteractionProgress> writer)
{
    private readonly Guid _id = Guid.NewGuid();
    private readonly long _start = Stopwatch.GetTimestamp();
    private readonly HashSet<int> _stops = [];
    private bool _firstEvent, _firstText, _firstReasoning;

    internal static GeminiProgressReporter? Create(ChannelWriter<GeminiInteractionProgress>? fallback, ChatOptions? options)
    {
        if (options?.AdditionalProperties?.TryGetValue(GeminiInteractionProgress.WriterKey, out var value) == true)
            fallback = value as ChannelWriter<GeminiInteractionProgress>
                ?? throw new ArgumentException("Gemini progress requires a transient ChannelWriter.", nameof(options));
        return fallback is null ? null : new(fallback);
    }

    internal void Report(GeminiInteractionProgressKind kind, int? index = null, string? type = null)
    {
        // Never wait for a full or closed channel. Progress is best effort.
        try { writer.TryWrite(new(_id, kind, Stopwatch.GetElapsedTime(_start), index, type)); }
        catch (Exception) { /* Observer failure must not break inference. */ }
    }

    internal void Frame(string eventType, JsonObject? payload, IReadOnlyList<ChatResponseUpdate> updates)
    {
        if (!_firstEvent)
        {
            _firstEvent = true;
            Report(GeminiInteractionProgressKind.FirstEvent);
        }
        if (eventType == "interaction.created") Report(GeminiInteractionProgressKind.InteractionAccepted);
        int? index = payload?["index"] is JsonValue v && v.TryGetValue<int>(out var i) ? i : null;
        if (eventType == "step.start")
            Report(GeminiInteractionProgressKind.StepStarted, index,
                GeminiReplayMetadata.ReadString((payload?["step"] as JsonObject)?["type"]));
        if (eventType == "step.stop" && index is { } n && _stops.Add(n))
            Report(GeminiInteractionProgressKind.StepCompleted, index);
        foreach (var update in updates)
        {
            foreach (var content in update.Contents)
            {
                if (!_firstReasoning && content is TextReasoningContent { Text.Length: > 0 })
                {
                    _firstReasoning = true;
                    Report(GeminiInteractionProgressKind.FirstReasoning, index);
                }
                if (!_firstText && content is TextContent { Text.Length: > 0 })
                {
                    _firstText = true;
                    Report(GeminiInteractionProgressKind.FirstText, index);
                }
                if (content is FunctionCallContent) Report(GeminiInteractionProgressKind.FunctionCallCompleted, index);
                else if (content is ToolCallContent or ToolResultContent)
                    Report(GeminiInteractionProgressKind.HostedToolCompleted, index);
            }
            if (update.FinishReason is not null) Report(GeminiInteractionProgressKind.Terminal);
        }
    }
}
