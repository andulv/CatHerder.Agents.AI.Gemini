using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Net.Http.Headers;
using System.Threading;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Logging;

namespace CatHerder.Agents.AI.Gemini;

/// <summary>
/// IChatClient for the Gemini Interactions API over raw HTTP.
/// Supports Gemini Interactions built-in server-side tools.
/// </summary>
public sealed class GeminiInteractionsChatClient : IChatClient
{
    internal const string ApiRevisionHeaderName = "Api-Revision";
    internal const string ApiRevisionHeaderValue = "2026-05-20";
    /// <summary>
    /// Call id → function name for calls whose result may still have to be sent in a later
    /// request without the call present. Gemini keeps the conversation server-side (chained
    /// via previous_interaction_id), so a tool-loop follow-up carries only the
    /// function_result parts — and `function_result.name` is required in practice: the live
    /// API rejects name-less results with HTTP 400 "function_response.name: Name cannot be
    /// empty" (Api-Revision 2026-05-20), although the published reference marks `name` as
    /// optional. Entries are recorded only for calls returned by Gemini responses/streams
    /// and are pruned only after the request carrying the result completed successfully, so
    /// retries after a failed request and sessions restored from persisted state keep
    /// working. Hosted in the session state bag (per run, persisted by the host) — never a
    /// static or instance-level cache.
    /// </summary>
    private const string FunctionNamesByCallIdStateKey = "catherder.agents.ai.gemini.function_names_by_call_id";

    private readonly HttpClient _httpClient;
    private readonly string _modelId;
    private readonly GeminiInteractionsChatClientOptions _options;
    private readonly ILogger? _logger;
    private readonly ChatClientMetadata _metadata;
    private readonly bool _disposeHttpClient;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };


    /// <summary>
    /// Initializes a new instance of the <see cref="GeminiInteractionsChatClient" /> class.
    /// </summary>
    /// <param name="httpClient">The HTTP client configured for the Gemini Interactions endpoint.</param>
    /// <param name="modelId">The default Gemini model ID.</param>
    /// <param name="options">Optional client behavior settings.</param>
    /// <param name="logger">Optional logger for diagnostics.</param>
    public GeminiInteractionsChatClient(
        HttpClient httpClient,
        string modelId,
        GeminiInteractionsChatClientOptions? options = null,
        ILogger? logger = null)
        : this(httpClient, modelId, options, logger, disposeHttpClient: false)
    {
    }

    internal GeminiInteractionsChatClient(
        HttpClient httpClient,
        string modelId,
        GeminiInteractionsChatClientOptions? options,
        ILogger? logger,
        bool disposeHttpClient)
    {
        ArgumentNullException.ThrowIfNull(httpClient);
        ArgumentException.ThrowIfNullOrWhiteSpace(modelId);

        _httpClient = httpClient;
        _modelId = modelId;
        _options = options ?? GeminiInteractionsChatClientOptions.Empty;
        _logger = logger;
        _metadata = new ChatClientMetadata("gemini-interactions", httpClient.BaseAddress, modelId);
        _disposeHttpClient = disposeHttpClient;
    }

    /// <inheritdoc />
    public async Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
        var resultCallIds = CollectFunctionResultCallIds(messageList);
        var request = BuildRequest(messageList, options, stream: false);
        _logger?.LogDebug("Sending Interactions request for model {ModelId}", options?.ModelId ?? _modelId);

        using var response = await SendInteractionRequestAsync(request, acceptEventStream: false, HttpCompletionOption.ResponseContentRead, cancellationToken);
        var responseBody = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var parsedError = TryParseGeminiError(responseBody);
            _logger?.LogError("Interactions API returned HTTP {StatusCode}", (int)response.StatusCode);

            throw new GeminiApiException(
                BuildErrorMessage(response.StatusCode, parsedError),
                response.StatusCode,
                parsedError?.Code,
                parsedError?.Status,
                responseBody);
        }

        JsonObject interaction;
        try
        {
            interaction = JsonNode.Parse(responseBody) as JsonObject
                ?? throw new GeminiProtocolException(
                    "Gemini Interactions response body must be a JSON object.",
                    operationName: nameof(GetResponseAsync),
                    jsonPath: "$");
        }
        catch (JsonException ex)
        {
            throw new GeminiProtocolException(
                "Gemini Interactions response body was not valid JSON.",
                operationName: nameof(GetResponseAsync),
                jsonPath: "$",
                innerException: ex);
        }
        catch (InvalidOperationException ex) when (ex is not GeminiProtocolException)
        {
            throw new GeminiProtocolException(
                "Gemini Interactions response body must be a JSON object.",
                operationName: nameof(GetResponseAsync),
                jsonPath: "$",
                innerException: ex);
        }

        cancellationToken.ThrowIfCancellationRequested();
        ValidateTerminalStatus(interaction, nameof(GetResponseAsync), allowMissing: true);
        var chatResponse = MapInteractionToChatResponse(interaction, request.Store, request.Model, _logger);

        // The request completed and its results were accepted: their call ids can never be
        // needed again. Pruning only here (after the response was mapped) means a 200 that
        // fails to parse keeps the entries for a retry.
        if (request.Store != false) PruneResolvedFunctionNames(resultCallIds);

        return chatResponse;
    }

    /// <inheritdoc />
    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
        var resultCallIds = CollectFunctionResultCallIds(messageList);
        var progress = GeminiProgressReporter.Create(_options.ProgressWriter, options);
        progress?.Report(GeminiInteractionProgressKind.RequestStarted);
        var completed = false;
        IAsyncEnumerator<ChatResponseUpdate>? sseEnumerator = null;

        try
        {
            var request = BuildRequest(messageList, options, stream: true);
            sseEnumerator = StreamWithSseAsync(request, progress, cancellationToken).GetAsyncEnumerator(cancellationToken);
            while (true)
            {
                var hasNext = await sseEnumerator.MoveNextAsync();
                if (!hasNext)
                {
                    break;
                }

                yield return sseEnumerator.Current;
            }

            // All updates were consumed without error: the results carried by this request
            // were accepted. An established stream that fails mid-way never reaches this
            // line, so its entries survive for the host's retry — the calls exist only in
            // Gemini's server-side history and cannot be re-derived from the request.
            if (request.Store != false) PruneResolvedFunctionNames(resultCallIds);
            completed = true;
        }
        finally
        {
            try
            {
                if (sseEnumerator is not null) await sseEnumerator.DisposeAsync();
            }
            finally
            {
                progress?.Report(completed ? GeminiInteractionProgressKind.Completed : GeminiInteractionProgressKind.Aborted);
            }
        }
    }

    private async IAsyncEnumerable<ChatResponseUpdate> StreamWithSseAsync(
        GeminiInteractionRequest request,
        GeminiProgressReporter? progress,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        _logger?.LogDebug("Starting Gemini Interactions SSE request for model {ModelId}", request.Model);

        HttpResponseMessage? response = null;

        try
        {
            response = await SendInteractionRequestAsync(request, acceptEventStream: true, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new GeminiSseNegotiationException(
                "Gemini Interactions SSE negotiation failed before response headers were received.",
                innerException: ex);
        }

        using (response)
        {
            progress?.Report(GeminiInteractionProgressKind.ResponseHeaders);
            if (!response.IsSuccessStatusCode)
            {
                // The error body says why (for example an unknown previous interaction id).
                string body;
                try
                {
                    body = await response.Content.ReadAsStringAsync(cancellationToken);
                }
                catch (Exception ex) when (ex is HttpRequestException or IOException)
                {
                    body = "";
                }

                var parsedError = TryParseGeminiError(body);
                throw new GeminiSseNegotiationException(
                    BuildErrorMessage(response.StatusCode, parsedError), response.StatusCode,
                    parsedError?.Code, parsedError?.Status, body);
            }

            if (!IsSseResponse(response))
            {
                var contentType = response.Content.Headers.ContentType?.ToString() ?? "(missing)";
                throw new GeminiSseNegotiationException($"Gemini Interactions SSE negotiation returned unexpected Content-Type '{contentType}'.");
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var reader = new StreamReader(stream);

            var reducer = new GeminiSseEventReducer(_logger, request.Store == false);
            var replay = request.Store == false ? new GeminiReplayAccumulator(request.Model) : null;
            var currentEvent = default(string);
            var currentData = new List<string>();

            while (true)
            {
                string? line;
                try
                {
                    line = await reader.ReadLineAsync(cancellationToken);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }

                if (line is null)
                {
                    break;
                }

                if (line.Length == 0)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    foreach (var update in ProcessSseFrame(reducer, currentEvent, currentData, replay, progress))
                    {
                        yield return update;
                    }

                    currentEvent = null;
                    currentData.Clear();
                    continue;
                }

                if (line.StartsWith(':'))
                {
                    continue;
                }

                if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase))
                {
                    currentEvent = line[6..].Trim();
                    continue;
                }

                if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                {
                    currentData.Add(line[5..].TrimStart());
                    continue;
                }

                _logger?.LogDebug("Ignoring an unrecognized Gemini SSE field.");
            }

            cancellationToken.ThrowIfCancellationRequested();
            foreach (var update in ProcessSseFrame(reducer, currentEvent, currentData, replay, progress))
            {
                yield return update;
            }

            if (!reducer.TerminalReceived)
            {
                throw new GeminiProtocolException(
                    "Gemini SSE stream ended before a terminal interaction event.",
                    operationName: nameof(GetStreamingResponseAsync),
                    jsonPath: "$.interaction.status");
            }
        }
    }

    internal HttpRequestMessage CreateInteractionRequestMessage(GeminiInteractionRequest request, bool acceptEventStream)
    {
        var json = JsonSerializer.Serialize(request, JsonOptions);

        var requestMessage = new HttpRequestMessage(HttpMethod.Post, acceptEventStream ? "interactions?alt=sse" : "interactions")
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };

        requestMessage.Headers.TryAddWithoutValidation(ApiRevisionHeaderName, ApiRevisionHeaderValue);

        if (acceptEventStream)
        {
            requestMessage.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));
        }

        return requestMessage;
    }

    private async Task<HttpResponseMessage> SendInteractionRequestAsync(
        GeminiInteractionRequest request,
        bool acceptEventStream,
        HttpCompletionOption completionOption,
        CancellationToken cancellationToken)
    {
        using var requestMessage = CreateInteractionRequestMessage(request, acceptEventStream);
        return await _httpClient.SendAsync(requestMessage, completionOption, cancellationToken);
    }

    internal GeminiInteractionRequest BuildRequest(IEnumerable<ChatMessage> messages, ChatOptions? options, bool stream)
    {
        var normalized = NormalizeMessages(messages, options?.Instructions);
        var providerOptions = GeminiInteractionsRequestOptions.Resolve(_options.RequestDefaults, options);
        var model = options?.ModelId ?? _modelId;
        if (providerOptions.Store == false && options?.ConversationId is not null)
            throw new ArgumentException("Stateless Gemini requests cannot use ConversationId.", nameof(options));
        if (providerOptions.Store != false && normalized.InputTurns.Any(message =>
            message.Role == ChatRole.Assistant && message.AdditionalProperties?.ContainsKey(GeminiReplayMetadata.Key) == true))
            throw new ArgumentException("Stateless Gemini history cannot be sent in stateful mode. Start a new conversation or retain the stateless policy.", nameof(options));
        return new GeminiInteractionRequest
        {
            Model = model,
            SystemInstruction = string.IsNullOrWhiteSpace(normalized.SystemInstruction) ? null : normalized.SystemInstruction,
            Input = providerOptions.Store == false
                ? MapInputSteps(normalized.InputTurns, model)
                : MapInput(normalized.InputTurns),
            GenerationConfig = MapChatOptionsToGenerationConfig(options, providerOptions),
            Store = providerOptions.Store,
            ServiceTier = providerOptions.ServiceTier,
            ResponseFormat = MapResponseFormat(options?.ResponseFormat, providerOptions.ImageOutput),
            Tools = MapTools(options),
            PreviousInteractionId = options?.ConversationId,
            Stream = stream ? true : null,
        };
    }

    private static NormalizedMessages NormalizeMessages(IEnumerable<ChatMessage> messages, string? optionInstructions)
    {
        var messageList = messages as IReadOnlyList<ChatMessage> ?? messages.ToList();
        foreach (var message in messageList)
        {
            if (message.Role != ChatRole.System && message.Role != ChatRole.User &&
                message.Role != ChatRole.Assistant && message.Role != ChatRole.Tool)
                throw new NotSupportedException($"Gemini Interactions cannot send the '{message.Role}' message role.");
        }
        var systemInstructionParts = new List<string>();

        if (!string.IsNullOrWhiteSpace(optionInstructions))
        {
            systemInstructionParts.Add(optionInstructions);
        }

        systemInstructionParts.AddRange(
            messageList
                .Where(message => message.Role == ChatRole.System)
                .Select(message => message.Text)
                .Where(text => !string.IsNullOrWhiteSpace(text))!);

        var systemInstruction = string.Join("\n", systemInstructionParts);

        return new NormalizedMessages(systemInstruction, messageList.Where(message => message.Role != ChatRole.System).ToList());
    }

    private static object MapInput(IReadOnlyList<ChatMessage> turns)
    {
        if (turns.Count == 0)
        {
            return string.Empty;
        }

        if (turns.Count == 1 && turns[0].Role == ChatRole.User)
        {
            var singleUserContent = MapTurnContent(turns[0], turns);
            if (singleUserContent.Count == 1 && singleUserContent[0].Type == "text")
            {
                return singleUserContent[0].Text ?? string.Empty;
            }

            return singleUserContent;
        }

        return MapInputSteps(turns);
    }

    private static List<object> MapInputSteps(IReadOnlyList<ChatMessage> turns, string? statelessModel = null)
    {
        var steps = new List<object>();
        var statelessCalls = statelessModel is null ? null : new Dictionary<string, string>(StringComparer.Ordinal);

        // Media that function_result cannot carry (PDF, audio), sent as user input right after
        // the function results it came from.
        var functionResultMedia = new List<GeminiInteractionContent>();

        foreach (var turn in turns)
        {
            if (turn.Role == ChatRole.Tool)
            {
                AddFunctionResultInputSteps(turn, turns, steps, functionResultMedia, statelessCalls);
                continue;
            }

            FlushFunctionResultMedia(steps, functionResultMedia);

            if (turn.Role == ChatRole.Assistant)
            {
                if (statelessModel is not null)
                {
                    var originalSteps = GeminiReplayMetadata.Read(turn, statelessModel);
                    foreach (var original in originalSteps)
                    {
                        foreach (var call in GeminiReplayMetadata.LocalCalls(original))
                        {
                            if (!statelessCalls!.TryAdd(call.Id, call.Name))
                                throw new ArgumentException("Duplicate unresolved local call ID in stateless history.");
                        }
                        steps.Add(original);
                    }
                }
                else AddAssistantInputSteps(turn, turns, steps);
                continue;
            }

            var content = MapTurnContent(turn, turns);
            if (content.FirstOrDefault(item => item.Type is not ("text" or "image" or "document" or "audio" or "video")) is { } unsupported)
            {
                throw new NotSupportedException($"Gemini Interactions cannot send '{unsupported.Type}' content in a {turn.Role} message.");
            }

            steps.Add(new GeminiInteractionInputStep
            {
                Type = "user_input",
                Content = content,
            });
        }

        FlushFunctionResultMedia(steps, functionResultMedia);
        return steps;
    }

    private static void AddAssistantInputSteps(ChatMessage turn, IReadOnlyList<ChatMessage> turns, List<object> steps)
    {
        var modelOutputContent = new List<GeminiInteractionContent>();

        void FlushModelOutput()
        {
            if (modelOutputContent.Count == 0) return;
            steps.Add(new GeminiInteractionInputStep
            {
                Type = "model_output",
                Content = modelOutputContent,
            });
            modelOutputContent = [];
        }

        foreach (var item in MapTurnContent(turn, turns))
        {
            if (item.Type == "function_call")
            {
                FlushModelOutput();
                steps.Add(new GeminiInteractionInputStep
                {
                    Type = "function_call",
                    Id = item.Id,
                    Name = item.Name,
                    Arguments = item.Arguments,
                });
                continue;
            }

            if (item.Type is not ("text" or "image" or "document" or "audio" or "video"))
            {
                throw new NotSupportedException($"Gemini Interactions cannot send '{item.Type}' content in an assistant message.");
            }

            modelOutputContent.Add(item);
        }

        FlushModelOutput();
    }

    private static void AddFunctionResultInputSteps(
        ChatMessage turn,
        IReadOnlyList<ChatMessage> turns,
        List<object> steps,
        List<GeminiInteractionContent> functionResultMedia,
        Dictionary<string, string>? statelessCalls)
    {
        foreach (var content in turn.Contents)
        {
            if (content is not FunctionResultContent functionResult)
            {
                throw new NotSupportedException(
                    $"Gemini Interactions cannot send '{content.GetType().Name}' content in a tool message; tool messages carry function results only.");
            }

            string name;
            if (statelessCalls is null)
                name = ResolveFunctionName(functionResult, turns);
            else if (!statelessCalls.Remove(functionResult.CallId, out name!))
                throw new ArgumentException("Stateless function results require a matching earlier original function call.");

            steps.Add(new GeminiInteractionInputStep
            {
                Type = "function_result",
                Name = name,
                CallId = functionResult.CallId,
                Result = ToFunctionResultValue(functionResult, functionResultMedia),
            });
        }
    }

    private static void FlushFunctionResultMedia(List<object> steps, List<GeminiInteractionContent> functionResultMedia)
    {
        if (functionResultMedia.Count == 0)
        {
            return;
        }

        steps.Add(new GeminiInteractionInputStep
        {
            Type = "user_input",
            Content = [new GeminiInteractionContent { Type = "text", Text = FunctionResultMediaIntro }, .. functionResultMedia],
        });
        functionResultMedia.Clear();
    }

    private static List<GeminiInteractionContent> MapTurnContent(ChatMessage message, IReadOnlyList<ChatMessage> turns)
    {
        var content = new List<GeminiInteractionContent>();
        var hasTextContent = false;

        foreach (var item in message.Contents)
        {
            switch (item)
            {
                case TextContent textContent:
                    if (textContent.Text is not null)
                    {
                        hasTextContent = true;
                        content.Add(new GeminiInteractionContent
                        {
                            Type = "text",
                            Text = textContent.Text,
                        });
                    }

                    break;

                case DataContent dataContent when dataContent.HasTopLevelMediaType("image"):
                    content.Add(MapImageContent(dataContent));
                    break;

                case UriContent uriContent when uriContent.HasTopLevelMediaType("image"):
                    content.Add(MapImageContent(uriContent));
                    break;

                case DataContent dataContent when dataContent.MediaType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase):
                    content.Add(MapDocumentContent(dataContent));
                    break;

                case UriContent uriContent when uriContent.MediaType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase):
                    content.Add(MapDocumentContent(uriContent));
                    break;

                case DataContent dataContent when dataContent.HasTopLevelMediaType("audio"):
                    content.Add(MapAudioContent(dataContent));
                    break;

                case UriContent uriContent when uriContent.HasTopLevelMediaType("audio"):
                    content.Add(MapAudioContent(uriContent));
                    break;

                case DataContent video when GeminiMediaOptions.IsVideoMime(video.MediaType):
                    content.Add(MapVideoContent(video));
                    break;

                case UriContent video when GeminiMediaOptions.IsVideoMime(video.MediaType):
                    content.Add(MapVideoContent(video));
                    break;

                case DataContent dataContent:
                    throw UnsupportedMediaType(dataContent.MediaType);

                case UriContent uriContent:
                    throw UnsupportedMediaType(uriContent.MediaType);

                case HostedFileContent hostedFile when message.Role == ChatRole.User:
                    content.Add(GeminiHostedFileMapper.Map(hostedFile));
                    break;

                case HostedFileContent:
                    throw new NotSupportedException("Hosted-file references are supported in user input only.");

                case FunctionCallContent functionCall:
                    // Deliberately not recorded in the call-id→name map: any result whose
                    // call is present in the same request resolves through the transcript
                    // lookup (TryResolveFunctionNameFromTranscript). Only calls returned by
                    // Gemini responses/streams can ever need the map, so carried request
                    // content (any provider) must not grow it.
                    content.Add(new GeminiInteractionContent
                    {
                        Type = "function_call",
                        Id = functionCall.CallId,
                        Name = functionCall.Name,
                        Arguments = functionCall.Arguments ?? new Dictionary<string, object?>(),
                    });

                    break;

                case FunctionResultContent functionResult:
                    var resolvedFunctionName = ResolveFunctionName(functionResult, turns);
                    content.Add(new GeminiInteractionContent
                    {
                        Type = "function_result",
                        Name = resolvedFunctionName,
                        CallId = functionResult.CallId,
                        Result = ToFunctionResultValue(functionResult, functionResultMedia: null),
                    });

                    break;

                // Hosted tool records are observational history. The server owns their
                // execution; never replay them as client function calls/results.
                case ToolCallContent or ToolResultContent when message.Role == ChatRole.Assistant:
                    break;

                case ToolCallContent or ToolResultContent:
                    throw new NotSupportedException("Hosted tool activity is supported only in assistant history.");

                // Reasoning and usage are observations, not request content.
                case TextReasoningContent or UsageContent when message.Role == ChatRole.Assistant:
                    break;

                default:
                    throw new NotSupportedException($"Gemini Interactions cannot send '{item.GetType().Name}' in a {message.Role} message.");
            }
        }

        if (!hasTextContent && !string.IsNullOrWhiteSpace(message.Text))
        {
            content.Add(new GeminiInteractionContent
            {
                Type = "text",
                Text = message.Text,
            });
        }

        if (content.Count == 0 && !(message.Role == ChatRole.Assistant &&
            message.Contents.Count > 0 && message.Contents.All(item =>
                item is ToolCallContent and not FunctionCallContent or ToolResultContent and not FunctionResultContent
                    or TextReasoningContent or UsageContent)))
        {
            content.Add(new GeminiInteractionContent
            {
                Type = "text",
                Text = string.Empty,
            });
        }

        return content;
    }

    /// <summary>
    /// Resolves the required `function_result.name`. Order: the call-id map (session state),
    /// a matching function_call in the same request's messages, then AdditionalProperties.
    /// The name cannot simply be omitted: the live API rejects name-less results with HTTP
    /// 400 "function_response.name: Name cannot be empty" (Api-Revision 2026-05-20),
    /// although the published reference marks `name` as optional.
    /// </summary>
    private static string ResolveFunctionName(FunctionResultContent functionResult, IReadOnlyList<ChatMessage> turns)
    {
        if (TryResolveFunctionNameFromSession(functionResult.CallId, out var sessionName))
        {
            return sessionName;
        }

        if (TryResolveFunctionNameFromTranscript(turns, functionResult.CallId, out var transcriptName))
        {
            return transcriptName;
        }

        if (functionResult.AdditionalProperties is { } additionalProperties)
        {
            foreach (var key in new[] { "name", "function_name", "functionName" })
            {
                if (additionalProperties.TryGetValue(key, out var value) && TryReadFunctionName(value) is { } stringValue)
                {
                    return stringValue;
                }
            }
        }

        throw new InvalidOperationException(
            $"Cannot serialize function_result for call_id '{functionResult.CallId}' because the function name could not be resolved from AgentSession.StateBag, transcript function_call content, or AdditionalProperties keys 'name', 'function_name', or 'functionName'.");
    }

    private static string? TryReadFunctionName(object? value)
    {
        var name = value switch
        {
            string text => text,
            JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
            JsonValue json when json.TryGetValue<string>(out var text) => text,
            _ => null,
        };
        return string.IsNullOrWhiteSpace(name) ? null : name;
    }

    private static bool TryResolveFunctionNameFromSession(string? callId, out string functionName)
    {
        functionName = string.Empty;
        if (string.IsNullOrWhiteSpace(callId))
        {
            return false;
        }

        var stateBag = AIAgent.CurrentRunContext?.Session?.StateBag;
        if (stateBag?.TryGetValue(FunctionNamesByCallIdStateKey, out Dictionary<string, string>? functionNamesByCallId) != true || functionNamesByCallId is null)
        {
            return false;
        }

        if (!functionNamesByCallId.TryGetValue(callId, out var foundName) || string.IsNullOrWhiteSpace(foundName))
        {
            return false;
        }

        functionName = foundName;
        return true;
    }

    private static bool TryResolveFunctionNameFromTranscript(IReadOnlyList<ChatMessage> turns, string? callId, out string functionName)
    {
        functionName = string.Empty;
        if (string.IsNullOrWhiteSpace(callId))
        {
            return false;
        }

        foreach (var turn in turns)
        {
            foreach (var functionCall in turn.Contents.OfType<FunctionCallContent>())
            {
                if (string.Equals(functionCall.CallId, callId, StringComparison.Ordinal) && !string.IsNullOrWhiteSpace(functionCall.Name))
                {
                    functionName = functionCall.Name;
                    return true;
                }
            }
        }

        return false;
    }

    private static void RememberFunctionName(string? callId, string? functionName)
    {
        if (string.IsNullOrWhiteSpace(callId) || string.IsNullOrWhiteSpace(functionName))
        {
            return;
        }

        var stateBag = AIAgent.CurrentRunContext?.Session?.StateBag;
        if (stateBag is null)
        {
            return;
        }

        var functionNamesByCallId = stateBag.GetValue<Dictionary<string, string>>(FunctionNamesByCallIdStateKey)
            ?? new Dictionary<string, string>(StringComparer.Ordinal);

        functionNamesByCallId[callId] = functionName;
        stateBag.SetValue(FunctionNamesByCallIdStateKey, functionNamesByCallId);
    }

    private static void RememberFunctionNames(IEnumerable<AIContent> contents)
    {
        foreach (var functionCall in contents.OfType<FunctionCallContent>())
        {
            RememberFunctionName(functionCall.CallId, functionCall.Name);
        }
    }

    /// <summary>Distinct non-empty call ids of the FunctionResultContent carried by the request input.</summary>
    private static List<string> CollectFunctionResultCallIds(IEnumerable<ChatMessage> messages)
    {
        var callIds = new List<string>();
        foreach (var message in messages)
        {
            foreach (var functionResult in message.Contents.OfType<FunctionResultContent>())
            {
                if (!string.IsNullOrWhiteSpace(functionResult.CallId) && !callIds.Contains(functionResult.CallId))
                {
                    callIds.Add(functionResult.CallId);
                }
            }
        }

        return callIds;
    }

    /// <summary>
    /// Removes map entries whose function_result left successfully with the completed
    /// request. Only called on success paths: a failed request keeps its entries so a retry
    /// can rebuild the same request.
    /// </summary>
    private static void PruneResolvedFunctionNames(IReadOnlyList<string> callIds)
    {
        if (callIds.Count == 0)
        {
            return;
        }

        var stateBag = AIAgent.CurrentRunContext?.Session?.StateBag;
        if (stateBag?.TryGetValue(FunctionNamesByCallIdStateKey, out Dictionary<string, string>? functionNamesByCallId) != true || functionNamesByCallId is null)
        {
            return;
        }

        var removed = false;
        foreach (var callId in callIds)
        {
            removed |= functionNamesByCallId.Remove(callId);
        }

        if (removed)
        {
            stateBag.SetValue(FunctionNamesByCallIdStateKey, functionNamesByCallId);
        }
    }

    private static object? ToFunctionResultValue(FunctionResultContent functionResult, List<GeminiInteractionContent>? functionResultMedia)
    {
        var result = functionResult.Result;
        if (result is null)
        {
            return null;
        }

        if (result is string text)
        {
            return text;
        }

        if (result is AIContent contentItem)
        {
            return MapFunctionResultContent(functionResult, [contentItem], functionResultMedia);
        }

        if (result is IEnumerable<AIContent> contentItems)
        {
            return MapFunctionResultContent(functionResult, contentItems, functionResultMedia);
        }

        // Structured results are data for the model, not typed result parts. Their properties
        // (e.g. "type") would collide with the part discriminator on the wire, so send them as text.
        return JsonSerializer.Serialize(result, JsonSerializerOptions.Default);
    }

    /// <summary>
    /// function_result carries only text and image parts. PDF and audio parts are moved to the
    /// user input that follows the function results (<paramref name="functionResultMedia"/>),
    /// and the result says so; anything else cannot be sent and throws.
    /// </summary>
    private static List<GeminiInteractionContent> MapFunctionResultContent(
        FunctionResultContent functionResult,
        IEnumerable<AIContent> contentItems,
        List<GeminiInteractionContent>? functionResultMedia)
    {
        var items = new List<GeminiInteractionContent>();
        foreach (var item in contentItems)
        {
            switch (item)
            {
                case TextContent textContent:
                    items.Add(new GeminiInteractionContent { Type = "text", Text = textContent.Text ?? string.Empty });
                    break;

                case DataContent dataContent when dataContent.HasTopLevelMediaType("image"):
                    items.Add(MapImageContent(dataContent));
                    break;

                case UriContent uriContent when uriContent.HasTopLevelMediaType("image"):
                    items.Add(MapImageContent(uriContent));
                    break;

                case DataContent or UriContent when functionResultMedia is not null && MapMovableMedia(item) is { } media:
                    functionResultMedia.Add(media);
                    items.Add(new GeminiInteractionContent
                    {
                        Type = "text",
                        Text = $"[{media.MimeType} returned; it follows in the next user input ({FunctionResultMediaIntro})]",
                    });
                    break;

                default:
                    throw new NotSupportedException(
                        $"Gemini Interactions cannot send {Describe(item)} in the result of function call '{functionResult.CallId}': function results carry text, images, PDFs and audio only.");
            }
        }

        return items;
    }

    private const string FunctionResultMediaIntro = "Media returned by the function calls above";

    private static GeminiInteractionContent? MapMovableMedia(AIContent item) => item switch
    {
        DataContent data when data.MediaType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) => MapDocumentContent(data),
        UriContent uri when uri.MediaType.Equals("application/pdf", StringComparison.OrdinalIgnoreCase) => MapDocumentContent(uri),
        DataContent data when data.HasTopLevelMediaType("audio") => MapAudioContent(data),
        UriContent uri when uri.HasTopLevelMediaType("audio") => MapAudioContent(uri),
        _ => null,
    };

    private static string Describe(AIContent item) => item switch
    {
        DataContent data => $"media type '{data.MediaType}'",
        UriContent uri => $"media type '{uri.MediaType}'",
        _ => $"'{item.GetType().Name}' content",
    };

    private static GeminiInteractionContent MapImageContent(DataContent image) => new()
    {
        Type = "image",
        MimeType = image.MediaType,
        Resolution = GeminiMediaOptions.Resolution(image, "image"),
        Data = Convert.ToBase64String(image.Data.ToArray()),
    };

    private static GeminiInteractionContent MapImageContent(UriContent image) => new()
    {
        Type = "image",
        MimeType = image.MediaType,
        Resolution = GeminiMediaOptions.Resolution(image, "image"),
        Uri = image.Uri.ToString(),
    };

    private static GeminiInteractionContent MapDocumentContent(DataContent document) => new()
    {
        Type = "document",
        MimeType = document.MediaType,
        Resolution = GeminiMediaOptions.Resolution(document, "document"),
        Data = Convert.ToBase64String(document.Data.ToArray()),
    };

    private static GeminiInteractionContent MapDocumentContent(UriContent document) => new()
    {
        Type = "document",
        MimeType = document.MediaType,
        Resolution = GeminiMediaOptions.Resolution(document, "document"),
        Uri = document.Uri.ToString(),
    };

    private static GeminiInteractionContent MapAudioContent(DataContent audio) => new()
    {
        Type = "audio",
        MimeType = audio.MediaType,
        Resolution = GeminiMediaOptions.Resolution(audio, "audio"),
        Data = Convert.ToBase64String(audio.Data.ToArray()),
    };

    private static GeminiInteractionContent MapAudioContent(UriContent audio) => new()
    {
        Type = "audio",
        MimeType = audio.MediaType,
        Resolution = GeminiMediaOptions.Resolution(audio, "audio"),
        Uri = audio.Uri.ToString(),
    };

    private static GeminiInteractionContent MapVideoContent(DataContent video) => new()
    {
        Type = "video",
        MimeType = video.MediaType,
        Resolution = GeminiMediaOptions.Resolution(video, "video"),
        Data = Convert.ToBase64String(video.Data.Span),
    };

    private static GeminiInteractionContent MapVideoContent(UriContent video) => new()
    {
        Type = "video",
        MimeType = video.MediaType,
        Resolution = GeminiMediaOptions.Resolution(video, "video"),
        Uri = video.Uri.ToString(),
    };

    private static NotSupportedException UnsupportedMediaType(string? mediaType) =>
        new($"Gemini Interactions does not support media type '{mediaType}' in messages. Supported media types are image/*, audio/*, application/pdf, and documented video types.");

    private static GeminiInteractionGenerationConfig? MapChatOptionsToGenerationConfig(ChatOptions? options,
        GeminiInteractionsRequestOptions providerOptions)
    {
        if (options?.FrequencyPenalty is not null)
            throw new NotSupportedException("Gemini Interactions does not support FrequencyPenalty.");
        if (options?.PresencePenalty is not null)
            throw new NotSupportedException("Gemini Interactions does not support PresencePenalty.");
        if (options?.AllowMultipleToolCalls == false)
            throw new NotSupportedException("Gemini Interactions cannot guarantee a single tool call per response.");

        IReadOnlyList<string>? stopSequences = null;
        if (options?.StopSequences is { Count: > 0 })
        {
            stopSequences = options.StopSequences.ToList();
        }

        var thinkingLevel = MapThinkingLevel(options);

        var generationConfig = new GeminiInteractionGenerationConfig
        {
            Temperature = options?.Temperature,
            MaxOutputTokens = options?.MaxOutputTokens,
            TopP = options?.TopP,
            TopK = options?.TopK,
            StopSequences = stopSequences,
            ThinkingSummaries = providerOptions.IncludeThinkingSummaries == false ? "none" : "auto",
            ThinkingLevel = thinkingLevel,
            Seed = options?.Seed,
            ToolChoice = MapToolChoice(options?.ToolMode),
        };

        return generationConfig.Temperature is null
            && generationConfig.MaxOutputTokens is null
            && generationConfig.TopP is null
            && generationConfig.TopK is null
            && generationConfig.StopSequences is null
            && generationConfig.ThinkingSummaries is null
            && generationConfig.ThinkingLevel is null
            && generationConfig.Seed is null
            && generationConfig.ToolChoice is null
            ? null
            : generationConfig;
    }

    /// <summary>
    /// Maps reasoning options to the Interactions thinking level. The typed
    /// <see cref="ReasoningOptions.Effort"/> is authoritative; the AdditionalProperties value
    /// is an extension channel for levels the typed enum has no member for (it never overrides
    /// an explicit typed value). The API's enum is minimal/low/medium/high — there is no off
    /// value, so "no thinking" maps to minimal (little to no thinking). An explicit off request
    /// (<c>reasoning.effort = none</c> or <c>reasoning.enabled = false</c>) is honored the same
    /// way.
    /// </summary>
    internal static string? MapThinkingLevel(ChatOptions? options)
    {
        if (options is null)
        {
            return null;
        }

        string? level = null;

        if (options.Reasoning is { } reasoning)
        {
            level = reasoning.Effort switch
            {
                ReasoningEffort.None => "minimal",
                ReasoningEffort.Low => "low",
                ReasoningEffort.Medium => "medium",
                ReasoningEffort.High => "high",
                ReasoningEffort.ExtraHigh => "high",
                _ => null,
            };
        }

        if (level is null
            && options.AdditionalProperties?.TryGetValue("reasoning.effort", out var rawEffort) == true
            && rawEffort is string rawEffortString
            && !string.IsNullOrWhiteSpace(rawEffortString))
        {
            var raw = rawEffortString.Trim().ToLowerInvariant();
            level = raw == "none" ? "minimal" : raw;
        }

        if (level is null
            && options.AdditionalProperties?.TryGetValue("reasoning.enabled", out var enabled) == true
            && enabled is bool enabledBool && !enabledBool)
        {
            level = "minimal";
        }

        return level;
    }

    private static object? MapToolChoice(ChatToolMode? mode)
    {
        if (mode is null) return null;
        if (mode == ChatToolMode.Auto) return "auto";
        if (mode == ChatToolMode.None) return "none";
        if (mode is RequiredChatToolMode required)
        {
            if (required.RequiredFunctionName is null) return "any";
            return new GeminiInteractionToolChoice
            {
                AllowedTools = new GeminiInteractionAllowedTools
                {
                    Mode = "any",
                    Tools = [required.RequiredFunctionName],
                },
            };
        }

        throw new NotSupportedException($"Gemini Interactions does not support tool mode '{mode.GetType().Name}'.");
    }

    private static object? MapResponseFormat(ChatResponseFormat? responseFormat, GeminiImageOutputOptions? imageOutput)
    {
        if (imageOutput is not null)
        {
            if (responseFormat is not (null or ChatResponseFormatText))
                throw new ArgumentException("Image output cannot be combined with structured JSON output.", nameof(responseFormat));
            if (responseFormat is ChatResponseFormatText && !imageOutput.IncludeText)
                throw new ArgumentException("Image-only output conflicts with an explicit text response format.", nameof(responseFormat));
            var image = new GeminiInteractionResponseFormat
            {
                Type = "image",
                MimeType = imageOutput.MimeType,
                AspectRatio = imageOutput.AspectRatio,
                ImageSize = imageOutput.ImageSize,
            };
            return imageOutput.IncludeText
                ? new GeminiInteractionResponseFormat[] { new() { Type = "text" }, image }
                : image;
        }
        return responseFormat switch
        {
            null => null,
            ChatResponseFormatText => null,
            ChatResponseFormatJson json => new GeminiInteractionResponseFormat
            {
                Type = "text",
                MimeType = "application/json",
                Schema = json.Schema,
            },
            _ => throw new NotSupportedException($"Gemini Interactions does not support response format '{responseFormat.GetType().Name}'."),
        };
    }

    private static IReadOnlyList<GeminiInteractionTool>? MapTools(ChatOptions? options)
    {
        var tools = new List<GeminiInteractionTool>();

        if (options?.Tools is { Count: > 0 } configuredTools)
        {
            foreach (var tool in configuredTools)
            {
                // Server-side tools: portable MEAI hosted tools first, then Gemini-only tools.
                // Each built-in type is sent once.
                var builtInType = tool switch
                {
                    HostedWebSearchTool => "google_search",
                    HostedCodeInterpreterTool => "code_execution",
                    GeminiBuiltInTool geminiTool => geminiTool.ToolType,
                    _ => null,
                };

                if (builtInType is not null)
                {
                    if (!tools.Any(t => string.Equals(t.Type, builtInType, StringComparison.Ordinal)))
                    {
                        tools.Add(new GeminiInteractionTool
                        {
                            Type = builtInType,
                        });
                    }
                    continue;
                }

                if (tool is not AIFunctionDeclaration function)
                {
                    throw new NotSupportedException($"Gemini Interactions does not support chat tool type '{tool.GetType().Name}'.");
                }

                tools.Add(new GeminiInteractionTool
                {
                    Type = "function",
                    Name = function.Name,
                    Description = function.Description,
                    Parameters = ParseSchema(function.JsonSchema),
                });
            }
        }

        if (tools.Count == 0)
        {
            return null;
        }

        return tools;
    }

    private static JsonElement ParseSchema(JsonElement schema)
    {
        using var document = JsonDocument.Parse(schema.GetRawText());
        return document.RootElement.Clone();
    }

    internal static ChatResponse MapInteractionToChatResponse(JsonObject interaction, bool? store, string? requestModel, ILogger? logger, bool rememberFunctionNames = true)
    {
        var interactionId = interaction["id"]?.GetValue<string>();
        var modelId = interaction["model"]?.GetValue<string>();
        var status = interaction["status"]?.GetValue<string>();
        if (interaction["steps"] is not JsonArray steps)
        {
            throw new GeminiProtocolException(
                $"Gemini Interactions response did not contain a 'steps' array. This client only supports the {ApiRevisionHeaderValue} steps schema.",
                operationName: nameof(GetResponseAsync),
                jsonPath: "$.steps",
                responseId: interactionId,
                modelId: modelId);
        }

        var contents = new List<AIContent>();

        var stepIndex = 0;
        foreach (var step in steps)
        {
            if (step is not JsonObject stepObject)
            {
                throw new GeminiProtocolException(
                    "Gemini Interactions response step must be a JSON object.",
                    operationName: nameof(GetResponseAsync),
                    jsonPath: $"$.steps[{stepIndex}]",
                    responseId: interactionId,
                    modelId: modelId);
            }

            MapStep(stepObject, contents, $"$.steps[{stepIndex}]", interactionId, modelId);
            stepIndex++;
        }

        var assistantMessage = new ChatMessage(ChatRole.Assistant, contents)
        {
            MessageId = interactionId,
        };

        var chatResponse = new ChatResponse(assistantMessage)
        {
            ResponseId = interactionId,
            RawRepresentation = interaction,
            ModelId = modelId,
            FinishReason = MapFinishReason(status),
        };

        // Map usage
        chatResponse.Usage = GeminiUsageMapper.Map(interaction["usage"]);
        if (store == false)
        {
            assistantMessage.AdditionalProperties = GeminiReplayMetadata.Create(requestModel!, steps);
        }
        else if (rememberFunctionNames) RememberFunctionNames(contents);

        if (store != false && !string.IsNullOrEmpty(interactionId))
        {
            chatResponse.ConversationId = interactionId;
        }

        logger?.LogDebug(
            "Interaction {Id} completed. Tokens: in={Input} out={Output} total={Total}",
            interactionId,
            chatResponse.Usage?.InputTokenCount,
            chatResponse.Usage?.OutputTokenCount,
            chatResponse.Usage?.TotalTokenCount);

        return chatResponse;
    }

    private static void MapStep(
        JsonObject step,
        List<AIContent> additionalContents,
        string stepPath,
        string? interactionId,
        string? modelId)
    {
        var type = GetRequiredString(step, "type", $"{stepPath}.type", interactionId, modelId);

        if (type == "model_output")
        {
            MapModelOutputStep(step, additionalContents, stepPath, interactionId, modelId);
            return;
        }

        if (type == "function_call")
        {
            AddFunctionCallContent(step, additionalContents, stepPath, interactionId, modelId);
            return;
        }

        if (GeminiBuiltInToolBridge.IsBuiltInToolCallType(type))
        {
            additionalContents.Add(GeminiBuiltInToolBridge.CreateToolCall(step));
            return;
        }

        if (GeminiBuiltInToolBridge.IsBuiltInToolResultType(type))
        {
            additionalContents.Add(GeminiBuiltInToolBridge.CreateToolResult(step));
            return;
        }

        if (type == "thought")
        {
            additionalContents.AddRange(GeminiThoughtMapper.Map(step,
                nameof(GetResponseAsync), stepPath));
            return;
        }

        // These are echoes of the caller's already-submitted input, not model output.
        if (type is "user_input" or "function_result") return;

        throw new GeminiProtocolException($"Unsupported Gemini response step '{type}'.",
            operationName: nameof(GetResponseAsync), jsonPath: $"{stepPath}.type",
            responseId: interactionId, modelId: modelId);
    }

    private static void MapModelOutputStep(
        JsonObject step,
        List<AIContent> additionalContents,
        string stepPath,
        string? interactionId,
        string? modelId)
    {
        if (step["content"] is not JsonArray contentBlocks)
        {
            throw new GeminiProtocolException(
                "Gemini model_output step must contain a 'content' array.",
                operationName: nameof(GetResponseAsync),
                jsonPath: $"{stepPath}.content",
                responseId: interactionId,
                modelId: modelId);
        }

        for (var contentIndex = 0; contentIndex < contentBlocks.Count; contentIndex++)
        {
            var contentBlock = contentBlocks[contentIndex];
            if (contentBlock is not JsonObject contentObject)
            {
                throw new GeminiProtocolException(
                    "Gemini model_output content block must be a JSON object.",
                    operationName: nameof(GetResponseAsync),
                    jsonPath: $"{stepPath}.content[{contentIndex}]",
                    responseId: interactionId,
                    modelId: modelId);
            }

            var contentPath = $"{stepPath}.content[{contentIndex}]";
            var type = GetRequiredString(contentObject, "type", $"{contentPath}.type", interactionId, modelId);
            if (type == "text")
            {
                var text = GetRequiredString(contentObject, "text", $"{contentPath}.text", interactionId, modelId, allowEmpty: true);
                if (text.Length > 0 || contentObject["annotations"] is not null)
                {
                    var textContent = new TextContent(text);
                    GeminiAnnotationMapper.Attach(textContent, contentObject["annotations"]);
                    additionalContents.Add(textContent);
                }

                continue;
            }

            if (type == "function_call")
            {
                AddFunctionCallContent(contentObject, additionalContents, contentPath, interactionId, modelId);
                continue;
            }

            if (type == "image")
            {
                additionalContents.Add(GeminiImageContentMapper.Map(
                    contentObject,
                    nameof(GetResponseAsync),
                    contentPath,
                    responseId: interactionId,
                    modelId: modelId));
                continue;
            }

            if (GeminiBuiltInToolBridge.IsBuiltInToolCallType(type))
            {
                additionalContents.Add(GeminiBuiltInToolBridge.CreateToolCall(contentObject));
                continue;
            }

            if (GeminiBuiltInToolBridge.IsBuiltInToolResultType(type))
            {
                additionalContents.Add(GeminiBuiltInToolBridge.CreateToolResult(contentObject));
                continue;
            }

            if (type == "thought")
            {
                additionalContents.AddRange(GeminiThoughtMapper.Map(contentObject,
                    nameof(GetResponseAsync), contentPath));
                continue;
            }

            throw new GeminiProtocolException($"Unsupported Gemini model output '{type}'.",
                operationName: nameof(GetResponseAsync), jsonPath: $"{contentPath}.type",
                responseId: interactionId, modelId: modelId);
        }
    }

    private static void AddFunctionCallContent(
        JsonObject payload,
        List<AIContent> additionalContents,
        string payloadPath,
        string? interactionId,
        string? modelId)
    {
        var callId = GetRequiredString(payload, "id", $"{payloadPath}.id", interactionId, modelId);
        var name = GetRequiredString(payload, "name", $"{payloadPath}.name", interactionId, modelId);
        var argumentsNode = payload["arguments"];
        if (argumentsNode is null)
        {
            throw new GeminiProtocolException(
                $"Gemini function call '{name}' has null arguments.",
                operationName: nameof(GetResponseAsync),
                jsonPath: $"{payloadPath}.arguments",
                responseId: interactionId,
                modelId: modelId);
        }

        if (argumentsNode is not JsonObject)
        {
            throw new GeminiProtocolException(
                $"Gemini function call '{name}' arguments must be a JSON object.",
                operationName: nameof(GetResponseAsync),
                jsonPath: $"{payloadPath}.arguments",
                responseId: interactionId,
                modelId: modelId);
        }

        if (additionalContents.OfType<FunctionCallContent>().Any(call => call.CallId == callId))
            throw new GeminiProtocolException("Gemini returned a duplicate local function call ID.",
                operationName: nameof(GetResponseAsync), jsonPath: $"{payloadPath}.id",
                responseId: interactionId, modelId: modelId);

        try
        {
            var argumentsJson = argumentsNode.ToJsonString();
            additionalContents.Add(FunctionCallContent.CreateFromParsedArguments(
                argumentsJson,
                callId,
                name,
                static json => JsonSerializer.Deserialize<Dictionary<string, object?>>(json)));
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            throw new GeminiProtocolException(
                $"Gemini function call '{name}' has invalid arguments.",
                operationName: nameof(GetResponseAsync),
                jsonPath: $"{payloadPath}.arguments",
                responseId: interactionId,
                modelId: modelId,
                innerException: ex);
        }
    }

    private static string GetRequiredString(JsonObject payload, string propertyName, string jsonPath, string? responseId, string? modelId, bool allowEmpty = false)
    {
        if (!payload.TryGetPropertyValue(propertyName, out var node) || node is null)
        {
            throw new GeminiProtocolException(
                $"Gemini response is missing required '{propertyName}'.",
                operationName: nameof(GetResponseAsync),
                jsonPath: jsonPath,
                responseId: responseId,
                modelId: modelId);
        }

        try
        {
            var value = node.GetValue<string>();
            if (allowEmpty || !string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or FormatException)
        {
            throw new GeminiProtocolException(
                $"Gemini response field '{propertyName}' must be a string.",
                operationName: nameof(GetResponseAsync),
                jsonPath: jsonPath,
                responseId: responseId,
                modelId: modelId,
                innerException: ex);
        }

        throw new GeminiProtocolException(
            $"Gemini response field '{propertyName}' must not be empty.",
            operationName: nameof(GetResponseAsync),
            jsonPath: jsonPath,
            responseId: responseId,
            modelId: modelId);
    }

    private IEnumerable<ChatResponseUpdate> ProcessSseFrame(GeminiSseEventReducer reducer, string? eventType, IReadOnlyList<string> dataLines, GeminiReplayAccumulator? replay, GeminiProgressReporter? progress)
    {
        if (string.IsNullOrWhiteSpace(eventType) && dataLines.Count == 0)
        {
            return [];
        }

        var payloadText = string.Join("\n", dataLines);
        if (string.Equals(eventType, "done", StringComparison.OrdinalIgnoreCase) || string.Equals(payloadText, "[DONE]", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        JsonObject? payload = null;
        if (!string.IsNullOrWhiteSpace(payloadText))
        {
            try
            {
                payload = JsonNode.Parse(payloadText) as JsonObject;
                if (payload is null)
                {
                    throw new GeminiProtocolException(
                        "Gemini SSE frame payload must be a JSON object.",
                        operationName: nameof(GetStreamingResponseAsync),
                        sseEventType: eventType,
                        jsonPath: "$");
                }
            }
            catch (JsonException ex)
            {
                throw new GeminiProtocolException(
                    "Gemini SSE frame payload was not valid JSON.",
                    operationName: nameof(GetStreamingResponseAsync),
                    sseEventType: eventType,
                    jsonPath: "$",
                    innerException: ex);
            }
        }

        if (string.IsNullOrWhiteSpace(eventType))
        {
            throw new GeminiProtocolException(
                "Gemini SSE frame had data but no event type.",
                operationName: nameof(GetStreamingResponseAsync),
                jsonPath: "event");
        }

        var updates = reducer.Reduce(eventType ?? string.Empty, payload);
        replay?.Observe(eventType!, payload);
        foreach (var update in updates)
        {
            update.RawRepresentation = payload;
            if (replay is null) RememberFunctionNames(update.Contents);
            else if (update.FinishReason is not null)
                {
                    update.AdditionalProperties ??= new();
                    foreach (var property in replay.Complete())
                        update.AdditionalProperties[property.Key] = property.Value;
                }
        }

        progress?.Frame(eventType!, payload, updates);
        return updates;
    }

    private static bool IsSseResponse(HttpResponseMessage response)
    {
        return string.Equals(
            response.Content.Headers.ContentType?.MediaType,
            "text/event-stream",
            StringComparison.OrdinalIgnoreCase);
    }

    internal static GeminiApiException CreateHttpFailure(System.Net.HttpStatusCode statusCode, string body)
    {
        var error = TryParseGeminiError(body);
        return new GeminiApiException(BuildErrorMessage(statusCode, error), statusCode, error?.Code, error?.Status, body);
    }

    private static GeminiApiError? TryParseGeminiError(string responseBody)
    {
        try
        {
            var root = JsonNode.Parse(responseBody)?.AsObject();
            var error = root?["error"]?.AsObject();
            if (error is null)
                return null;

            var code = TryGetString(error["code"]);
            var message = TryGetString(error["message"]);
            var status = TryGetString(error["status"]);
            return new GeminiApiError(code, message, status);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException)
        {
            return null;
        }
    }

    private static string BuildErrorMessage(System.Net.HttpStatusCode statusCode, GeminiApiError? error)
    {
        if (error is null)
            return $"Gemini Interactions API request failed with HTTP {(int)statusCode} ({statusCode}).";

        var details = new List<string>();
        if (!string.IsNullOrWhiteSpace(error.Status))
            details.Add($"status={error.Status}");
        if (!string.IsNullOrWhiteSpace(error.Code))
            details.Add($"code={error.Code}");

        var suffix = details.Count > 0
            ? $" [{string.Join(", ", details)}]"
            : string.Empty;

        if (!string.IsNullOrWhiteSpace(error.Message))
            return $"Gemini API error: {error.Message}{suffix}";

        return $"Gemini Interactions API request failed with HTTP {(int)statusCode} ({statusCode}){suffix}.";
    }

    private static string? TryGetString(JsonNode? node)
    {
        if (node is null)
            return null;

        return node switch
        {
            JsonValue value when value.TryGetValue<string>(out var asString) => asString,
            JsonValue value when value.TryGetValue<int>(out var asInt) => asInt.ToString(),
            JsonValue value when value.TryGetValue<long>(out var asLong) => asLong.ToString(),
            _ => node.ToJsonString(),
        };
    }

    internal static GeminiApiException CreateInteractionFailure(JsonObject payload, string? status)
    {
        var error = payload["error"] as JsonObject ?? payload;
        var message = TryGetString(error["message"]) ?? $"Gemini interaction failed ({status ?? "error"}).";
        var code = TryGetString(error["code"]);
        var providerStatus = TryGetString(error["status"]) ?? status;
        return new GeminiApiException(message, (System.Net.HttpStatusCode?)null, code,
            providerStatus, payload.ToJsonString());
    }

    internal static void ValidateTerminalStatus(JsonObject interaction, string operationName,
        bool allowMissing = false, string? eventType = null)
    {
        var status = interaction["status"] is JsonValue value && value.TryGetValue<string>(out var text)
            ? text : null;
        if (interaction["error"] is not null || status?.ToLowerInvariant() is "error" or "failed" or "cancelled" or "canceled")
            throw CreateInteractionFailure(interaction, status);

        if (status is null && allowMissing && interaction["status"] is null) return;
        if (MapFinishReason(status) is not null) return;

        throw new GeminiProtocolException(
            $"Gemini interaction has an unknown or non-terminal status '{status ?? "(missing)"}'.",
            operationName: operationName, sseEventType: eventType,
            jsonPath: eventType is null ? "$.status" : "$.interaction.status",
            responseId: TryGetString(interaction["id"]), modelId: TryGetString(interaction["model"]));
    }

    internal static ChatFinishReason? MapFinishReason(string? status)
    {
        return status?.ToLowerInvariant() switch
        {
            null or "" => null,
            "completed" => ChatFinishReason.Stop,
            "requires_action" => ChatFinishReason.ToolCalls,
            "max_tokens" or "truncated" or "incomplete" => ChatFinishReason.Length,
            "content_filter" or "safety" or "blocked" => ChatFinishReason.ContentFilter,
            _ => null,
        };
    }

    private sealed record GeminiApiError(string? Code, string? Message, string? Status);

    private sealed record NormalizedMessages(string SystemInstruction, IReadOnlyList<ChatMessage> InputTurns);

    /// <inheritdoc />
    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        ArgumentNullException.ThrowIfNull(serviceType);
        if (serviceKey is not null) return null;
        if (serviceType == typeof(ChatClientMetadata)) return _metadata;
        if (serviceType.IsInstanceOfType(this)) return this;
        return null;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposeHttpClient)
        {
            _httpClient.Dispose();
        }
    }

}
