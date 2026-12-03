using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>A stored interaction snapshot. Usage is cumulative, not a delta. Failed and
/// cancelled interactions are returned as states, with provider details in RawRepresentation.</summary>
public sealed record GeminiInteractionSnapshot(string Id, string Status, string? ModelId,
    UsageDetails? Usage, JsonElement RawRepresentation)
{
    /// <summary>True while the server is actively executing this interaction.</summary>
    public bool IsInProgress => Status == "in_progress";

    /// <summary>Maps a completed stored interaction to MEAI without network access or tool execution.</summary>
    public ChatResponse ToChatResponse()
    {
        if (Status != "completed")
            throw new InvalidOperationException("Only completed interactions can be converted to a chat response.");
        if (RawRepresentation.ValueKind != JsonValueKind.Object ||
            JsonNode.Parse(RawRepresentation.GetRawText()) is not JsonObject interaction ||
            GeminiReplayMetadata.ReadString(interaction["id"]) != Id ||
            GeminiReplayMetadata.ReadString(interaction["status"]) != Status)
            throw new GeminiProtocolException("Snapshot ID or status does not match its raw interaction.", operationName: nameof(ToChatResponse));
        var response = GeminiInteractionsChatClient.MapInteractionToChatResponse(interaction, true, ModelId, null, rememberFunctionNames: false);
        if (response.Messages.SelectMany(message => message.Contents).OfType<FunctionCallContent>().Any())
            throw new NotSupportedException("Completed snapshot conversion does not expose historical local function calls as executable MEAI content. Inspect the raw snapshot instead.");
        return response;
    }
}

/// <summary>A raw background stream event. Only non-null EventId values are usable as
/// resume cursors. This is never an executable MEAI tool-call update.</summary>
public sealed record GeminiBackgroundEvent(string Type, string? EventId, JsonElement RawRepresentation);

/// <summary>Explicit stored-interaction operations. The caller authorizes the resource,
/// controls polling and recovery, and owns the durable interaction ID and event checkpoint.</summary>
public interface IGeminiInteractionLifecycleClient : IDisposable
{
    /// <summary>Starts one stored background model interaction. No automatic retry.</summary>
    Task<GeminiInteractionSnapshot> StartBackgroundAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default);
    /// <summary>Reads a stored interaction without starting new inference.</summary>
    Task<GeminiInteractionSnapshot> GetAsync(string interactionId, CancellationToken cancellationToken = default);
    /// <summary>Explicitly asks the server to cancel the selected interaction.</summary>
    Task<GeminiInteractionSnapshot> CancelAsync(string interactionId, CancellationToken cancellationToken = default);
    /// <summary>Explicitly deletes the selected stored interaction.</summary>
    Task DeleteAsync(string interactionId, CancellationToken cancellationToken = default);
    /// <summary>Polls until the interaction is not in progress or the wait budget expires.
    /// Cancelling the wait does not cancel the server interaction.</summary>
    Task<GeminiInteractionSnapshot> WaitAsync(string interactionId, TimeSpan pollInterval,
        TimeSpan timeout, CancellationToken cancellationToken = default);
    /// <summary>Reads a stored background model event stream once, optionally from a
    /// committed cursor. The caller persists processed IDs and never resumes a completed stream.
    /// ID-less control events may repeat; do not add their usage or execute their calls.</summary>
    IAsyncEnumerable<GeminiBackgroundEvent> StreamBackgroundEventsAsync(string interactionId,
        string? lastEventId = null, IEnumerable<string>? processedEventIds = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Lifecycle client for the pinned Gemini Developer API Interactions revision.
/// It never invokes local functions, retries inference or automatically deletes resources.</summary>
public sealed class GeminiInteractionLifecycleClient : IGeminiInteractionLifecycleClient
{
    private readonly HttpClient _http;
    private readonly GeminiInteractionsChatClient _requestBuilder;
    private readonly bool _ownsHttp;
    private bool _disposed;

    /// <summary>Uses a configured HTTP client with an absolute API base URI ending in a slash.
    /// The HTTP client is borrowed unless disposeHttpClient is true.</summary>
    public GeminiInteractionLifecycleClient(HttpClient httpClient, string modelId,
        GeminiInteractionsChatClientOptions? options = null, bool disposeHttpClient = false, ILogger? logger = null)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        if (httpClient.BaseAddress is not { IsAbsoluteUri: true } address ||
            !address.AbsolutePath.EndsWith('/') || address.Query.Length != 0 || address.Fragment.Length != 0)
            throw new ArgumentException("Configure an absolute API base URI ending in a slash.", nameof(httpClient));
        _http = httpClient;
        _requestBuilder = new GeminiInteractionsChatClient(httpClient, modelId, options, logger);
        _ownsHttp = disposeHttpClient;
    }

    /// <inheritdoc />
    public async Task<GeminiInteractionSnapshot> StartBackgroundAsync(IEnumerable<ChatMessage> messages,
        ChatOptions? options = null, CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(messages);
        cancellationToken.ThrowIfCancellationRequested();
        var request = _requestBuilder.BuildRequest(messages, options, stream: false);
        if (request.Store == false)
            throw new NotSupportedException("Background interactions require server storage.");
        using var httpRequest = _requestBuilder.CreateInteractionRequestMessage(
            request with { Background = true, Store = true, Stream = false }, acceptEventStream: false);
        return await ReadSnapshotAsync(httpRequest, null, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<GeminiInteractionSnapshot> GetAsync(string interactionId, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Get, PathFor(interactionId));
        return await ReadSnapshotAsync(request, interactionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<GeminiInteractionSnapshot> CancelAsync(string interactionId, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Post, PathFor(interactionId) + "/cancel");
        return await ReadSnapshotAsync(request, interactionId, cancellationToken);
    }

    /// <inheritdoc />
    public async Task DeleteAsync(string interactionId, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(HttpMethod.Delete, PathFor(interactionId));
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
    }

    /// <inheritdoc />
    public async Task<GeminiInteractionSnapshot> WaitAsync(string interactionId, TimeSpan pollInterval,
        TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (pollInterval <= TimeSpan.Zero || pollInterval > TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(pollInterval));
        if (timeout <= TimeSpan.Zero || timeout > TimeSpan.FromDays(1))
            throw new ArgumentOutOfRangeException(nameof(timeout));
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        budget.CancelAfter(timeout);
        try
        {
            while (true)
            {
                budget.Token.ThrowIfCancellationRequested();
                var snapshot = await GetAsync(interactionId, budget.Token);
                if (!snapshot.IsInProgress) return snapshot;
                await Task.Delay(pollInterval, budget.Token);
            }
        }
        catch (OperationCanceledException) when (budget.IsCancellationRequested && !cancellationToken.IsCancellationRequested)
        {
            throw new TimeoutException("The local interaction wait budget expired. The server interaction was not cancelled.");
        }
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<GeminiBackgroundEvent> StreamBackgroundEventsAsync(string interactionId,
        string? lastEventId = null, IEnumerable<string>? processedEventIds = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var path = PathFor(interactionId) + "?stream=true";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        if (processedEventIds is not null)
            foreach (var id in processedEventIds)
                seen.Add(ValidateCursor(id));
        if (lastEventId is not null)
        {
            seen.Add(ValidateCursor(lastEventId));
            path += "&last_event_id=" + Uri.EscapeDataString(lastEventId);
        }

        using var request = CreateRequest(HttpMethod.Get, path);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        if (!string.Equals(response.Content.Headers.ContentType?.MediaType, "text/event-stream", StringComparison.OrdinalIgnoreCase))
            throw Protocol("Expected a background event stream.", "BackgroundStream");

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var reader = new StreamReader(stream);
        var data = new List<string>();
        string? eventName = null;
        while (true)
        {
            var line = await reader.ReadLineAsync(cancellationToken);
            if (line is null)
                throw Protocol("Background stream ended before a terminal event. Reconnect from the last committed cursor.", "BackgroundStream");
            if (line.Length != 0)
            {
                if (line.StartsWith("event:", StringComparison.Ordinal))
                    eventName = line[6..].Trim();
                else if (line.StartsWith("data:", StringComparison.Ordinal))
                    data.Add(line.Length > 5 && line[5] == ' ' ? line[6..] : line[5..]);
                continue;
            }

            if (data.Count == 0) { eventName = null; continue; }
            var payload = ParseObject(string.Join("\n", data), "BackgroundStream");
            data.Clear();
            var type = ReadString(payload, "event_type") ?? eventName;
            if (string.IsNullOrWhiteSpace(type) || (eventName is not null && eventName != type))
                throw Protocol("Missing or inconsistent background event type.", "BackgroundStream");
            eventName = null;
            if (type == "error")
                throw GeminiInteractionsChatClient.CreateInteractionFailure(payload, null);

            var resource = payload["interaction"] as JsonObject;
            var returnedId = resource is null ? ReadString(payload, "interaction_id") : ReadString(resource, "id");
            if (returnedId is not null && returnedId != interactionId)
                throw Protocol("Background event belongs to another interaction.", "BackgroundStream");
            var terminal = type is "interaction.completed" or "interaction.failed" or "interaction.cancelled"
                or "interaction.requires_action" or "interaction.incomplete" or "interaction.requires_continuation";
            if (terminal && resource is not null)
                _ = Snapshot(resource, interactionId);

            var cursor = ReadString(payload, "event_id");
            if (cursor == "unset" || string.IsNullOrWhiteSpace(cursor)) cursor = null;
            if (cursor is null && type is not ("interaction.created" or "interaction.status_update"
                or "step.start" or "step.stop") && !terminal)
                throw Protocol("Background data event has no durable resume cursor. Use GetAsync to recover the snapshot.", "BackgroundStream");
            if (cursor is not null)
            {
                if (!IsValidCursor(cursor))
                    throw Protocol("Invalid provider event cursor.", "BackgroundStream");
                if (!seen.Add(cursor))
                {
                    if (terminal) yield break;
                    continue;
                }
            }
            yield return new GeminiBackgroundEvent(type, cursor, JsonSerializer.SerializeToElement(payload));
            if (terminal) yield break;
        }
    }

    private HttpRequestMessage CreateRequest(HttpMethod method, string path)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var request = new HttpRequestMessage(method, path);
        request.Headers.TryAddWithoutValidation(GeminiInteractionsChatClient.ApiRevisionHeaderName,
            GeminiInteractionsChatClient.ApiRevisionHeaderValue);
        return request;
    }

    private async Task<GeminiInteractionSnapshot> ReadSnapshotAsync(HttpRequestMessage request,
        string? expectedId, CancellationToken cancellationToken)
    {
        using var response = await _http.SendAsync(request, cancellationToken);
        await EnsureSuccessAsync(response, cancellationToken);
        return Snapshot(ParseObject(await response.Content.ReadAsStringAsync(cancellationToken), "Lifecycle"), expectedId);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response, CancellationToken cancellationToken)
    {
        if (!response.IsSuccessStatusCode)
            throw GeminiInteractionsChatClient.CreateHttpFailure(response.StatusCode,
                await response.Content.ReadAsStringAsync(cancellationToken));
    }

    private static GeminiInteractionSnapshot Snapshot(JsonObject payload, string? expectedId)
    {
        var id = ReadString(payload, "id");
        var status = ReadString(payload, "status");
        if (id is null || !IsValidInteractionId(id) || (expectedId is not null && id != expectedId))
            throw Protocol("Invalid or mismatched interaction ID in response.", "Lifecycle");
        if (status is not ("in_progress" or "requires_action" or "completed" or "failed" or
            "cancelled" or "incomplete" or "requires_continuation"))
            throw Protocol("Missing or unknown interaction status.", "Lifecycle");
        return new GeminiInteractionSnapshot(id, status, ReadString(payload, "model"),
            GeminiUsageMapper.Map(payload["usage"]), JsonSerializer.SerializeToElement(payload));
    }

    private static JsonObject ParseObject(string text, string operation)
    {
        try { return JsonNode.Parse(text) as JsonObject ?? throw Protocol("Expected a JSON object.", operation); }
        catch (JsonException ex) { throw new GeminiProtocolException("Malformed interaction JSON.", operationName: operation, innerException: ex); }
    }

    private static string? ReadString(JsonObject payload, string key)
        => payload[key] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool IsValidInteractionId(string id) => id.Length is > 0 and <= 4096 &&
        id != "." && id != ".." && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-' or '.');

    private static string PathFor(string interactionId)
        => interactionId is not null && IsValidInteractionId(interactionId)
            ? "interactions/" + Uri.EscapeDataString(interactionId)
            : throw new ArgumentException("Expected an opaque interaction resource ID.", nameof(interactionId));

    private static bool IsValidCursor(string id) => !string.IsNullOrWhiteSpace(id) &&
        id.Length <= 8192 && id != "unset" && !id.Any(char.IsControl);

    private static string ValidateCursor(string id) => IsValidCursor(id) ? id :
        throw new ArgumentException("Expected a durable event cursor.", nameof(id));

    private static GeminiProtocolException Protocol(string message, string operation)
        => new(message, operationName: operation);

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _requestBuilder.Dispose();
        if (_ownsHttp) _http.Dispose();
    }
}
