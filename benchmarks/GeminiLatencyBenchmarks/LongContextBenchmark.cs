using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CatHerder.Agents.AI.Gemini;
using Google.GenAI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

/// <summary>
/// Plan 082: deterministic large-context conversation benchmark. It is deliberately separate from
/// Plan 081's six-path matrix so the latter remains reproducible. Live mode is hard-gated by model
/// limits, request/token/cost caps and a timeout; the default path is an offline dry-run/self-test.
/// </summary>
internal static class LongContextBenchmark
{
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/";
    private const string Help = """
        Usage:
          --long-context [--dry-run | --self-test | --capability-check | --live]
            [--model ID] [--sizes 1k,10k,50k,100k,200k,500k,750k,900k]
            [--blocks 1] [--continuations 3] [--arms all|stateful,stateless,generate]
            [--layers all|raw|chat|agent] [--seed 8201] [--count-tokens]
            [--add-boundary] [--cleanup-interactions] [--out PATH]

        Live mode additionally requires explicit caps:
          --max-requests N --max-input-tokens N --usd-cap DECIMAL --timeout-seconds N
          --input-price-per-million DECIMAL --cached-price-per-million DECIMAL
          --output-price-per-million DECIMAL --pricing-tier-tokens N
          optional --input-price-per-million-high DECIMAL --cached-price-per-million-high DECIMAL
                   --output-price-per-million-high DECIMAL

        Live uses GOOGLE_API_KEY and GEMINI_INTERACTIONS_MODEL unless --model is supplied.
        The default invocation is a dry-run; no paid inference is sent. --capability-check performs
        only the models/{id} metadata GET and prints verified model limits.
        """;

    private static readonly int[] DefaultSizes = [1_000, 10_000, 50_000, 100_000, 200_000, 500_000, 750_000, 900_000];
    private static readonly string[] AllArms = ["stateful", "stateless", "generate"];
    private static readonly string[] AllLayers = ["raw", "chat", "agent"];

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Contains("--help"))
        {
            Console.WriteLine(Help);
            return 0;
        }

        if (args.Contains("--self-test"))
        {
            await RunSelfTestAsync();
            return 0;
        }

        var options = LongOptions.Parse(args);
        if (args.Contains("--capability-check"))
        {
            var capabilityCheck = await FetchCapabilityAsync(options);
            var manifest = LongPreflightFactory.Create(options, capabilityCheck);
            if (options.OutputPath is { } path)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
                await System.IO.File.WriteAllTextAsync(path, JsonSerializer.Serialize(manifest) + System.Environment.NewLine);
                Console.WriteLine($"Capability preflight: {Path.GetFullPath(path)}");
            }
            Console.WriteLine(JsonSerializer.Serialize(manifest));
            return 0;
        }

        var preflight = LongPreflightFactory.Create(options);
        var outputPath = options.OutputPath ?? Path.Combine("artifacts", "benchmarks",
            $"plan082-{(options.Live ? "live" : "dry")}-{DateTimeOffset.UtcNow:yyyyMMdd-HHmmss-fff}.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        await System.IO.File.WriteAllTextAsync(outputPath, string.Empty);
        AppendJson(outputPath, preflight);

        if (!options.Live)
        {
            Console.WriteLine(JsonSerializer.Serialize(preflight));
            Console.WriteLine($"Dry-run only. No API request was sent. Manifest: {Path.GetFullPath(outputPath)}");
            return 0;
        }

        var capability = await LongPreflightModel.FetchAsync(options.Model, options.ApiKey!);
        preflight = LongPreflightFactory.Create(options, capability);
        AppendJson(outputPath, preflight);
        Console.WriteLine(JsonSerializer.Serialize(preflight));

        if (preflight.UnsupportedSizes.Length > 0)
        {
            Console.WriteLine("Unsupported sizes are report-only; they will not be dispatched.");
        }
        if (!preflight.WithinCaps)
        {
            throw new InvalidOperationException("The approved caps do not cover the requested long-context matrix. No inference was sent.");
        }

        var accepted = preflight.SupportedSizes;
        if (accepted.Length == 0)
        {
            Console.WriteLine("No requested size is supported by the verified model limit.");
            return 2;
        }

        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(options.TimeoutSeconds));
        using var pool = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) };
        var budget = new LongBudget(options.MaxRequests!.Value, options.MaxInputTokens!.Value, options.UsdCap!.Value, options.Pricing!);
        var calibrationBySize = new Dictionary<int, LongCorpus>();
        var rows = new List<LongSample>();
        foreach (var size in accepted)
        for (var block = 1; block <= options.Blocks; block++)
        for (var layerPosition = 0; layerPosition < options.Layers.Length; layerPosition++)
        for (var armPosition = 0; armPosition < options.Arms.Length; armPosition++)
        {
            timeout.Token.ThrowIfCancellationRequested();
            var layer = options.Layers[(layerPosition + block) % options.Layers.Length];
            var arm = options.Arms[(armPosition + block + layerPosition) % options.Arms.Length];
            var seed = options.Seed + block * 7919 + armPosition * 101 + layerPosition * 17;
            var corpus = LongCorpus.Create(size, seed);
            LongCorpus calibrated;
            if (!options.CountTokens)
            {
                calibrated = corpus;
            }
            else if (calibrationBySize.TryGetValue(size, out var calibration))
            {
                calibrated = LongCorpus.Create(size, seed, calibration.CharCount) with
                {
                    EstimatedTokens = calibration.MeasuredTokens ?? size,
                    TokenMethod = $"calibrated shape from GenerateContent countTokens at seed {calibration.SeedText}",
                    TokenCalibrationMethod = "shared calibration per target size",
                };
            }
            else
            {
                calibrated = await CalibrateIfRequestedAsync(corpus, options, capability, budget, outputPath, timeout.Token);
                calibrationBySize[size] = calibrated;
            }
            Console.WriteLine($"Running size={size} block={block} layer={layer} arm={arm} estimatedTokens={calibrated.EstimatedTokens}");
            var sample = await RunSampleAsync(options, capability, calibrated, arm, layer, pool, budget, timeout.Token);
            rows.Add(sample);
            AppendJson(outputPath, sample);
            Console.WriteLine(sample.Error is null && sample.Correct
                ? $"  PASS {sample.TotalMs:F0} ms calls={sample.Requests.Count} bytes={sample.RequestBytes}/{sample.ResponseBytes}"
                : $"  FAIL {sample.Error ?? "incorrect"}");
        }

        var end = new
        {
            type = "long-context-end",
            samples = rows.Count,
            correct = rows.Count(r => r.Correct && r.Error is null),
            requests = budget.RequestsUsed,
            reservedInputTokens = budget.ReservedInputTokens,
            reservedUsd = budget.ReservedUsd,
            usdCap = options.UsdCap,
            accepted,
        };
        AppendJson(outputPath, end);
        Console.WriteLine(JsonSerializer.Serialize(end));
        Console.WriteLine($"Raw samples: {Path.GetFullPath(outputPath)}");
        return rows.All(r => r.Correct && r.Error is null) ? 0 : 1;
    }

    private static async Task<LongCorpus> CalibrateIfRequestedAsync(LongCorpus corpus, LongOptions options,
        LongModelCapability capability, LongBudget budget, string outputPath, CancellationToken ct)
    {
        if (!options.CountTokens || options.Live == false) return corpus;
        using var http = NewHttp(options.ApiKey!);
        var previousEstimate = corpus.EstimatedTokens;
        var adjusted = corpus;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            budget.ReserveCountRequest(adjusted.EstimatedTokens);
            using var body = new StringContent(new JsonObject
            {
                ["contents"] = new JsonArray(new JsonObject
                {
                    ["role"] = "user",
                    ["parts"] = new JsonArray(new JsonObject { ["text"] = adjusted.Text }),
                }),
            }.ToJsonString(), Encoding.UTF8, "application/json");
            using var request = new HttpRequestMessage(HttpMethod.Post,
                $"models/{Uri.EscapeDataString(options.Model)}:countTokens") { Content = body };
            request.Headers.TryAddWithoutValidation("x-goog-api-key", options.ApiKey!);
            var requestBytes = (await body.ReadAsByteArrayAsync(ct)).LongLength;
            var clock = Stopwatch.StartNew();
            HttpResponseMessage? response = null;
            JsonObject json;
            try
            {
                response = await http.SendAsync(request, ct);
                var responseBytes = await response.Content.ReadAsByteArrayAsync(ct);
                clock.Stop();
                JsonNode? parsed = null;
                try { parsed = JsonNode.Parse(responseBytes); } catch (JsonException) { }
                AppendJson(outputPath, new
                {
                    Type = "long-context-count-tokens",
                    Model = options.Model,
                    TargetTokens = adjusted.TargetTokens,
                    Attempt = attempt + 1,
                    Status = (int)response.StatusCode,
                    HttpMs = clock.Elapsed.TotalMilliseconds,
                    RequestBytes = requestBytes,
                    ResponseBytes = responseBytes.LongLength,
                    TotalTokens = parsed?["totalTokens"]?.GetValue<int>(),
                    CachedTokens = parsed?["cachedContentTokenCount"]?.GetValue<int>(),
                    Error = (string?)null,
                });
                response.EnsureSuccessStatusCode();
                json = parsed!.AsObject();
            }
            catch (Exception ex)
            {
                clock.Stop();
                AppendJson(outputPath, new
                {
                    Type = "long-context-count-tokens",
                    Model = options.Model,
                    TargetTokens = adjusted.TargetTokens,
                    Attempt = attempt + 1,
                    Status = (int?)response?.StatusCode ?? 0,
                    HttpMs = clock.Elapsed.TotalMilliseconds,
                    RequestBytes = requestBytes,
                    ResponseBytes = 0L,
                    TotalTokens = (int?)null,
                    CachedTokens = (int?)null,
                    Error = ex.GetType().Name,
                });
                response?.Dispose();
                throw;
            }
            response.Dispose();
            var measured = json["totalTokens"]?.GetValue<int>() ?? throw new InvalidOperationException("countTokens response omitted totalTokens.");
            adjusted = adjusted with { MeasuredTokens = measured, TokenCalibrationMethod = "generate-content-countTokens" };
            var ratio = (double)adjusted.TargetTokens / measured;
            if (Math.Abs(ratio - 1) <= .05 || attempt == 3) break;
            adjusted = LongCorpus.Create(adjusted.TargetTokens, options.Seed,
                Math.Clamp((int)Math.Round(adjusted.CharCount * ratio), 1, capability.InputLimit * 4 + 16_384));
        }

        if (adjusted.MeasuredTokens is { } measuredFinal &&
            Math.Abs((double)measuredFinal / adjusted.TargetTokens - 1) > .05)
        {
            throw new InvalidOperationException($"Corpus calibration for {adjusted.TargetTokens:N0} tokens ended at {measuredFinal:N0}, outside ±5%.");
        }

        return adjusted with { EstimatedTokens = adjusted.MeasuredTokens ?? previousEstimate };
    }

    private static async Task<LongSample> RunSampleAsync(LongOptions options, LongModelCapability capability,
        LongCorpus corpus, string arm, string layer, HttpMessageHandler pool, LongBudget budget, CancellationToken ct)
    {
        var requests = new List<LongRequestObservation>();
        var fixture = options.Live ? null : new LongFixture(arm, corpus);
        var wire = new LongWire((HttpMessageHandler?)fixture ?? pool, requests, budget,
            arm, options, capability, ct);
        using var holder = new HttpClient(wire, disposeHandler: false) { BaseAddress = new Uri(Endpoint) };
        holder.DefaultRequestHeaders.TryAddWithoutValidation("x-goog-api-key", options.ApiKey ?? "fixture-key");
        var expectedCalls = 1 + options.Continuations;
        var clock = Stopwatch.StartNew();
        string? error = null;
        var correct = false;
        var startedAllocated = GC.GetTotalAllocatedBytes(false);
        try
        {
            if (layer == "raw")
                correct = await RunRawAsync(holder, options, corpus, arm, requests, ct);
            else
                correct = await RunClientAsync(holder, options, corpus, arm, layer, requests, ct);
        }
        catch (Exception ex) { error = ex.GetType().Name; }
        clock.Stop();
        var allocated = GC.GetTotalAllocatedBytes(false) - startedAllocated;
        var cleanupAttempts = 0;
        var cleanupFailures = 0;
        var cleanupMs = 0d;
        if (options.Live && options.CleanupInteractions && arm == "stateful")
        {
            var cleanupClock = Stopwatch.StartNew();
            using var cleanupHttp = new HttpClient(pool, disposeHandler: false) { BaseAddress = new Uri(Endpoint) };
            cleanupHttp.DefaultRequestHeaders.TryAddWithoutValidation("x-goog-api-key", options.ApiKey!);
            foreach (var id in requests.Select(r => r.RequestId).Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal))
            {
                cleanupAttempts++;
                budget.ReserveControlRequest();
                try
                {
                    using var delete = await cleanupHttp.DeleteAsync("interactions/" + Uri.EscapeDataString(id!), ct);
                    if (!delete.IsSuccessStatusCode) cleanupFailures++;
                }
                catch { cleanupFailures++; }
            }
            cleanupClock.Stop();
            cleanupMs = cleanupClock.Elapsed.TotalMilliseconds;
        }

        return new LongSample(
            "long-context-sample", arm, layer, options.Model, corpus.TargetTokens,
            corpus.EstimatedTokens, corpus.MeasuredTokens, options.StoreMode, options.Seed,
            correct, error, clock.Elapsed.TotalMilliseconds, allocated,
            requests.Count, expectedCalls, SumBytes(requests, r => r.RequestBytes),
            SumBytes(requests, r => r.ResponseBytes), cleanupMs, cleanupAttempts, cleanupFailures,
            requests.ToArray(), corpus.Manifest);
    }

    private static async Task<bool> RunRawAsync(HttpClient http, LongOptions options, LongCorpus corpus,
        string arm, List<LongRequestObservation> requests, CancellationToken ct)
    {
        var interactions = arm != "generate";
        var stateless = arm == "stateless";
        var state = new LongRawState();
        var userText = LongPrompts.Setup(corpus);
        for (var turn = 0; turn <= options.Continuations; turn++)
        {
            if (turn > 0) userText = LongPrompts.Continuation(corpus, turn - 1);
            var body = BuildRawRequest(options, corpus, arm, userText, state, turn);
            using var request = new HttpRequestMessage(HttpMethod.Post,
                interactions ? "interactions" : $"models/{Uri.EscapeDataString(options.Model)}:generateContent")
            {
                Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
            };
            if (interactions) request.Headers.TryAddWithoutValidation("Api-Revision", "2026-05-20");
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseContentRead, ct);
            response.EnsureSuccessStatusCode();
            var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!.AsObject();
            var result = state.ApplyResponse(interactions, root, stateless);
            if (!LongPrompts.Matches(corpus, turn, result, options.Continuations)) return false;
        }
        return state.ModelRequests == 1 + options.Continuations;
    }

    private static JsonObject BuildRawRequest(LongOptions options, LongCorpus corpus, string arm, string userText,
        LongRawState state, int turn)
    {
        var interactions = arm != "generate";
        var config = new JsonObject
        {
            [interactions ? "thinking_level" : "thinkingConfig"] = interactions
                ? JsonValue.Create("low")!
                : new JsonObject { ["thinkingLevel"] = "LOW", ["includeThoughts"] = false },
            [interactions ? "max_output_tokens" : "maxOutputTokens"] = options.OutputTokens,
        };
        if (interactions) config["thinking_summaries"] = "none";

        if (!interactions)
        {
            if (turn == 0)
                state.GenerateContents.Add(LongNodeHelpers.LongGenerateUser(userText));
            else
                state.GenerateContents.Add(LongNodeHelpers.LongGenerateUser(userText));
            return new JsonObject
            {
                ["contents"] = state.GenerateContents.DeepClone(),
                ["generationConfig"] = config,
            };
        }

        var body = new JsonObject { ["model"] = options.Model, ["generation_config"] = config };
        if (arm == "stateless")
        {
            body["store"] = false;
            state.InteractionHistory.Add(LongNodeHelpers.LongInteractionInput(userText));
            body["input"] = state.InteractionHistory.DeepClone();
        }
        else if (state.InteractionId is { } id)
        {
            body["previous_interaction_id"] = id;
            body["input"] = JsonValue.Create(userText)!;
        }
        else body["input"] = JsonValue.Create(userText)!;
        return body;
    }

    private static async Task<bool> RunClientAsync(HttpClient http, LongOptions options, LongCorpus corpus,
        string arm, string layer, List<LongRequestObservation> observations, CancellationToken ct)
    {
        IChatClient chat;
        Client? sdk = null;
        if (arm == "generate")
        {
            sdk = new Client(vertexAI: false, apiKey: options.ApiKey ?? "fixture-key", clientOptions: new Google.GenAI.Types.ClientOptions
            {
                HttpClientFactory = () => http,
            });
            chat = sdk.AsGeminiGenerateContentChatClient(options.Model);
        }
        else
        {
            var defaults = new GeminiInteractionsChatClientOptions
            {
                RequestDefaults = new GeminiInteractionsRequestOptions
                {
                    IncludeThinkingSummaries = false,
                    Store = arm == "stateless" ? false : null,
                },
            };
            chat = http.AsGeminiInteractionsChatClient(options.Model, defaults);
        }

        using (chat)
        {
            var chatOptions = new ChatOptions
            {
                MaxOutputTokens = options.OutputTokens,
                Reasoning = new ReasoningOptions { Effort = ReasoningEffort.Low, Output = ReasoningOutput.None },
            };
            if (layer == "agent")
            {
                var agent = new ChatClientAgent(chat, new ChatClientAgentOptions { Name = "LongContextBenchmark", ChatOptions = chatOptions });
                var session = await agent.CreateSessionAsync(cancellationToken: ct);
                for (var turn = 0; turn <= options.Continuations; turn++)
                {
                    var prompt = turn == 0 ? LongPrompts.Setup(corpus) : LongPrompts.Continuation(corpus, turn - 1);
                    var response = await agent.RunAsync(prompt, session, cancellationToken: ct);
                    if (!LongPrompts.Matches(corpus, turn, response.Text, options.Continuations)) return false;
                }
                return true;
            }

            var messages = new List<ChatMessage>();
            for (var turn = 0; turn <= options.Continuations; turn++)
            {
                var prompt = turn == 0 ? LongPrompts.Setup(corpus) : LongPrompts.Continuation(corpus, turn - 1);
                messages.Add(new ChatMessage(ChatRole.User, prompt));
                var response = await chat.GetResponseAsync(messages, chatOptions, ct);
                if (!LongPrompts.Matches(corpus, turn, response.Text, options.Continuations)) return false;
                if (arm == "stateful")
                {
                    chatOptions.ConversationId = response.ConversationId ?? throw new InvalidOperationException("Stateful Interactions omitted ConversationId.");
                    messages.Clear();
                }
                else messages.AddRange(response.Messages);
            }
            return true;
        }
    }

    private static long SumBytes(IReadOnlyList<LongRequestObservation> requests, Func<LongRequestObservation, long> select)
        => requests.Sum(select);

    private static HttpClient NewHttp(string apiKey)
    {
        var http = new HttpClient { BaseAddress = new Uri(Endpoint) };
        http.DefaultRequestHeaders.TryAddWithoutValidation("x-goog-api-key", apiKey);
        return http;
    }

    private static Task<LongModelCapability> FetchCapabilityAsync(LongOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ApiKey))
            throw new InvalidOperationException("Capability check requires GOOGLE_API_KEY (or --api-key). No inference is sent.");
        return LongPreflightModel.FetchAsync(options.Model, options.ApiKey);
    }

    private static void AppendJson<T>(string path, T value) =>
        System.IO.File.AppendAllText(path, JsonSerializer.Serialize(value) + System.Environment.NewLine);

    private static async Task RunSelfTestAsync()
    {
        var failures = new List<string>();
        var corpus = LongCorpus.Create(1_000, 8201);
        if (!corpus.Text.Contains(corpus.EarlyFact) || !corpus.Text.Contains(corpus.MiddleFact) || !corpus.Text.Contains(corpus.RecentFact))
            failures.Add("corpus facts");
        var second = LongCorpus.Create(1_000, 8202);
        if (Convert.ToHexString(corpus.Hash) == Convert.ToHexString(second.Hash)) failures.Add("seed separation");
        if (LongCorpus.Create(1_000, 8201).Text != corpus.Text) failures.Add("determinism");

        var testBudget = new LongBudget(10, 10_000, 1m,
            new LongPricing(1m, 1m, 1m, 1_000_000, null, null, null));
        try { testBudget.ReserveInference(20_000, 1, false); failures.Add("budget reject"); }
        catch (InvalidOperationException) { }

        var options = new LongOptions
        {
            Live = false,
            Model = "gemini-probe",
            Sizes = [1_000],
            Arms = ["stateful", "stateless", "generate"],
            Layers = ["raw", "chat", "agent"],
            Blocks = 1,
            Continuations = 2,
            OutputTokens = 512,
            TimeoutSeconds = 10,
            Seed = 8201,
            SafetyHeadroomTokens = 512,
            ApiKey = "fixture-key",
            CountTokens = false,
            AddBoundary = false,
        };
        var capability = new LongModelCapability("fixture", 1_048_576, 65_536,
            ["generateContent"], DateTimeOffset.UtcNow.ToString("O"), "fixture");
        var missingCaps = false;
        try
        {
            LongOptions.Parse(["--long-context", "--live", "--model", "fixture"]);
        }
        catch (InvalidOperationException) { missingCaps = true; }
        if (!missingCaps) failures.Add("live caps");
        var boundedCapability = new LongModelCapability("small", 5_000, 1_000,
            ["generateContent"], DateTimeOffset.UtcNow.ToString("O"), "fixture");
        var blocked = LongPreflightFactory.Create(options with
        {
            Sizes = [10_000], AddBoundary = false,
        }, boundedCapability);
        if (blocked.UnsupportedSizes.Length != 1) failures.Add("unsupported limit");

        using var pool = new SocketsHttpHandler();
        foreach (var arm in options.Arms)
        foreach (var layer in options.Layers)
        {
            var runBudget = new LongBudget(20, 1_000_000, 100m,
                new LongPricing(1m, 1m, 1m, 1_000_000, null, null, null));
            var sample = await RunSampleAsync(options, capability, corpus, arm, layer, pool, runBudget,
                CancellationToken.None);
            if (!sample.Correct || sample.Error is not null || sample.Requests.Count != 3)
            {
                failures.Add($"{arm}/{layer}: {sample.Error ?? "incorrect"} / {sample.Requests.Count} requests");
                continue;
            }

            var continuation = sample.Requests.Skip(1).ToArray();
            if (arm == "stateful" && continuation.Any(r => !r.PreviousInteraction))
                failures.Add($"{arm}/{layer}: missing previous interaction");
            if (arm == "stateless" && (sample.Requests.Any(r => r.Store != false) || continuation.Any(r => r.PreviousInteraction)))
                failures.Add($"{arm}/{layer}: stateless storage wire");
            if (arm == "stateless" && continuation.Any(r => r.LosslessReplay != true))
                failures.Add($"{arm}/{layer}: replay signature");
        }

        if (failures.Count > 0) throw new InvalidOperationException("Long-context self-test failed: " + string.Join(", ", failures));
        Console.WriteLine("LONG-CONTEXT SELF-TEST PASSED (9 paths: corpus, state/replay wire, exact answers, budgets)");
    }
}

internal sealed record LongOptions
{
    public bool Live { get; init; }
    public string? ApiKey { get; init; }
    public required string Model { get; init; }
    public required int[] Sizes { get; init; }
    public required string[] Arms { get; init; }
    public required string[] Layers { get; init; }
    public int Blocks { get; init; }
    public int Continuations { get; init; }
    public int OutputTokens { get; init; }
    public int TimeoutSeconds { get; init; }
    public int Seed { get; init; }
    public int SafetyHeadroomTokens { get; init; }
    public int? MaxRequests { get; init; }
    public long? MaxInputTokens { get; init; }
    public decimal? UsdCap { get; init; }
    public LongPricing? Pricing { get; init; }
    public bool CountTokens { get; init; }
    public bool AddBoundary { get; init; }
    public bool CleanupInteractions { get; init; }
    public string StoreMode => "default-or-false";
    public string? OutputPath { get; init; }

    public static LongOptions Parse(string[] args)
    {
        string? Value(string key) { var i = Array.IndexOf(args, key); return i < 0 ? null : i + 1 < args.Length ? args[i + 1] : throw new ArgumentException(key + " requires a value."); }
        int? Int(string key) => Value(key) is { } v ? int.Parse(v, CultureInfo.InvariantCulture) : null;
        long? Long(string key) => Value(key) is { } v ? long.Parse(v, CultureInfo.InvariantCulture) : null;
        decimal? Decimal(string key) => Value(key) is { } v ? decimal.Parse(v, CultureInfo.InvariantCulture) : null;
        bool Flag(string key) => args.Contains(key);
        var live = Flag("--live");
        var apiKey = Value("--api-key") ?? System.Environment.GetEnvironmentVariable("GOOGLE_API_KEY");
        var model = Value("--model") ?? System.Environment.GetEnvironmentVariable("GEMINI_INTERACTIONS_MODEL");
        if (string.IsNullOrWhiteSpace(model) && !live && !Flag("--capability-check")) model = "gemini-4-neon";
        if (string.IsNullOrWhiteSpace(model)) throw new InvalidOperationException("Set GEMINI_INTERACTIONS_MODEL or --model.");
        var sizes = ParseTokens(Value("--sizes") ?? string.Join(',', LongContextBenchmarkSizes));
        var arms = ParseList(Value("--arms") ?? "stateful,stateless,generate", ["stateful", "stateless", "generate"]);
        var layers = ParseList(Value("--layers") ?? "raw,chat,agent", ["raw", "chat", "agent"]);
        var maxRequests = Int("--max-requests");
        var maxInput = Long("--max-input-tokens");
        var usdCap = Decimal("--usd-cap");
        var inputPrice = Decimal("--input-price-per-million");
        var cachedPrice = Decimal("--cached-price-per-million");
        var outputPrice = Decimal("--output-price-per-million");
        LongPricing? pricing = inputPrice is { } i && cachedPrice is { } c && outputPrice is { } o
            ? new LongPricing(i, c, o, Int("--pricing-tier-tokens") ?? int.MaxValue,
                Decimal("--input-price-per-million-high"), Decimal("--cached-price-per-million-high"),
                Decimal("--output-price-per-million-high"))
            : null;
        if (live)
        {
            if (string.IsNullOrWhiteSpace(apiKey)) throw new InvalidOperationException("Live mode requires GOOGLE_API_KEY/--api-key.");
            if (maxRequests is null || maxRequests <= 0) throw new InvalidOperationException("Live mode requires an explicit positive --max-requests.");
            if (maxInput is null || maxInput <= 0) throw new InvalidOperationException("Live mode requires an explicit positive --max-input-tokens.");
            if (usdCap is null || usdCap <= 0 || pricing is null) throw new InvalidOperationException("Live mode requires --usd-cap and all base pricing rates.");
            if (Int("--timeout-seconds") is null) throw new InvalidOperationException("Live mode requires an explicit --timeout-seconds.");
        }

        return new LongOptions
        {
            Live = live,
            ApiKey = apiKey,
            Model = model,
            Sizes = sizes,
            Arms = arms,
            Layers = layers,
            Blocks = Math.Max(1, Int("--blocks") ?? 1),
            Continuations = Int("--continuations") ?? 3,
            OutputTokens = Int("--max-output-tokens") ?? 512,
            TimeoutSeconds = Int("--timeout-seconds") ?? 120,
            Seed = Int("--seed") ?? 8201,
            SafetyHeadroomTokens = Int("--headroom-tokens") ?? 4_096,
            MaxRequests = maxRequests,
            MaxInputTokens = maxInput,
            UsdCap = usdCap,
            Pricing = pricing,
            CountTokens = Flag("--count-tokens"),
            AddBoundary = Flag("--add-boundary"),
            CleanupInteractions = Flag("--cleanup-interactions"),
            OutputPath = Value("--out"),
        };
    }

    private static string[] ParseList(string input, string[] allowed)
    {
        var values = input == "all" ? allowed : input.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (values.Length == 0 || values.Any(v => !allowed.Contains(v))) throw new ArgumentException("Invalid list.");
        return values.Distinct(StringComparer.Ordinal).ToArray();
    }

    private static int[] ParseTokens(string text) => text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(v => v.EndsWith('k') ? int.Parse(v[..^1]) * 1000 : int.Parse(v)).ToArray();

    private const string LongContextBenchmarkSizes = "1k,10k,50k,100k,200k,500k,750k,900k";
}

internal sealed record LongPricing(decimal InputPerMillion, decimal CachedPerMillion, decimal OutputPerMillion,
    int TierTokens, decimal? InputPerMillionHigh, decimal? CachedPerMillionHigh, decimal? OutputPerMillionHigh)
{
    public decimal InputRate(int logicalInputTokens) => logicalInputTokens > TierTokens
        ? InputPerMillionHigh ?? InputPerMillion : InputPerMillion;
    public decimal CachedRate(int logicalInputTokens) => logicalInputTokens > TierTokens
        ? CachedPerMillionHigh ?? CachedPerMillion : CachedPerMillion;
    public decimal OutputRate(int logicalInputTokens) => logicalInputTokens > TierTokens
        ? OutputPerMillionHigh ?? OutputPerMillion : OutputPerMillion;
}

internal sealed record LongModelCapability(string Name, int InputLimit, int OutputLimit,
    IReadOnlyList<string> Methods, string FetchedAt, string Source);

internal static class LongPreflightModel
{
    internal static async Task<LongModelCapability> FetchAsync(string model, string apiKey)
    {
        using var http = new HttpClient { BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/") };
        http.DefaultRequestHeaders.TryAddWithoutValidation("x-goog-api-key", apiKey);
        using var response = await http.GetAsync("models/" + Uri.EscapeDataString(model));
        response.EnsureSuccessStatusCode();
        var root = JsonNode.Parse(await response.Content.ReadAsStringAsync())!.AsObject();
        var methods = root["supportedGenerationMethods"] is JsonArray array
            ? array.Select(x => x?.ToString() ?? string.Empty).Where(x => x.Length > 0).ToArray()
            : [];
        return new LongModelCapability(
            root["name"]?.ToString() ?? model,
            root["inputTokenLimit"]?.GetValue<int>() ?? 0,
            root["outputTokenLimit"]?.GetValue<int>() ?? 0,
            methods,
            DateTimeOffset.UtcNow.ToString("O"),
            "GET /v1beta/models/{model}");
    }
}

internal sealed record LongPreflight(
    string Type, string Model, bool Live, int[] RequestedSizes, int[] SupportedSizes, int[] UnsupportedSizes,
    int Blocks, int Continuations, string[] Arms, string[] Layers, long EstimatedInputTokenExposure,
    int EstimatedRequests, decimal EstimatedWorstCaseUsd, decimal? UsdCap, long? MaxInputTokens,
    int? MaxRequests, bool WithinCaps, string[] Notes, LongModelCapability? Capability);

internal static class LongPreflightFactory
{
    internal static LongPreflight Create(LongOptions options, LongModelCapability? capability = null)
    {
        var requestsPerChain = 1 + options.Continuations;
        var arms = options.Arms.Length;
        var layers = options.Layers.Length;
        var cells = arms * layers;
        var requested = options.Sizes.ToList();
        if (capability is not null && options.AddBoundary)
        {
            var usable = capability.InputLimit - options.SafetyHeadroomTokens - options.OutputTokens;
            var boundary = Math.Max(0, (int)Math.Floor(0.95 * usable));
            if (boundary > 0 && !requested.Contains(boundary)) requested.Add(boundary);
        }
        var supported = capability is null ? requested.ToArray() : requested.Where(size =>
            size + options.SafetyHeadroomTokens + options.OutputTokens <= capability.InputLimit).ToArray();
        var unsupported = capability is null ? [] : requested.Except(supported).ToArray();
        var inferenceInput = supported.Sum(s => (long)s * requestsPerChain * options.Blocks * cells);
        // Calibrate one synthetic shape per target size; harmless per-arm/block nonce changes keep
        // the same character and token shape. Four attempts is the maximum per target.
        var countCalls = options.CountTokens ? 4L * supported.Length : 0;
        var countInput = options.CountTokens
            ? supported.Sum(s => (long)s * 4)
            : 0;
        var cleanupCalls = options.CleanupInteractions && options.Arms.Contains("stateful")
            ? requestsPerChain * options.Blocks * options.Layers.Length * supported.Length
            : 0;
        var logicalTokens = inferenceInput + countInput;
        var logicalOutput = (long)options.OutputTokens * requestsPerChain * options.Blocks * cells * supported.Length;
        var requests = checked((int)(requestsPerChain * options.Blocks * cells * supported.Length + countCalls + cleanupCalls));
        decimal worstUsd = 0;
        if (options.Pricing is { } price)
        {
            foreach (var size in supported)
                worstUsd += requestsPerChain * options.Blocks * cells *
                    ((decimal)size * price.InputRate(size) / 1_000_000m +
                     (decimal)options.OutputTokens * price.OutputRate(size) / 1_000_000m);
        }
        var notes = new List<string>
        {
            capability is null ? "Dry-run capability is unverified; live run fetches model metadata before inference." : $"Verified input/output limit: {capability.InputLimit:N0}/{capability.OutputLimit:N0}.",
            "Input exposure uses target logical context × setup/continuation requests × cells × blocks; conservative and uncached.",
            options.CountTokens ? $"Count-token calibration adds up to {countCalls:N0} requests and {countInput:N0} logical input tokens to the bound." : "Count-token calibration is off; target size is a local estimate until the pilot.",
            options.CleanupInteractions ? $"Explicit cleanup adds up to {cleanupCalls:N0} Interactions DELETE control requests." : "Cleanup is off; stateful interaction retention remains and is reported in the run evidence.",
            options.Pricing is null ? "No complete pricing supplied: USD estimate is unresolved and live mode is blocked." : $"Worst-case uncached estimate: ${worstUsd:N4}; output exposure {logicalOutput:N0} tokens.",
            "No prompt bodies, signatures or credentials are written to JSONL.",
        };
        var within = !options.Live ||
            (options.MaxRequests is { } mr && requests <= mr &&
             options.MaxInputTokens is { } mt && logicalTokens <= mt &&
             options.UsdCap is { } cap && options.Pricing is not null && worstUsd <= cap);
        return new LongPreflight("long-context-preflight", options.Model, options.Live, requested.ToArray(),
            supported, unsupported, options.Blocks, options.Continuations, options.Arms, options.Layers,
            logicalTokens, requests, worstUsd, options.UsdCap, options.MaxInputTokens, options.MaxRequests,
            within, notes.ToArray(), capability);
    }
}

internal sealed record LongRequestBudgetGate(int ModelRequests, long InputTokens, decimal OutputCost);

internal sealed class LongBudget(int maximumRequests, long maximumInputTokens, decimal maximumUsd, LongPricing pricing)
{
    public int RequestsUsed { get; private set; }
    public long ReservedInputTokens { get; private set; }
    public decimal ReservedUsd { get; private set; }

    public void ReserveInference(long inputTokens, int outputTokens, bool cached)
    {
        var nextRequests = RequestsUsed + 1;
        var nextInput = ReservedInputTokens + inputTokens;
        var rate = cached ? pricing.CachedRate((int)inputTokens) : pricing.InputRate((int)inputTokens);
        var nextUsd = ReservedUsd + inputTokens * rate / 1_000_000m + outputTokens * pricing.OutputRate((int)inputTokens) / 1_000_000m;
        if (nextRequests > maximumRequests) throw new InvalidOperationException("Long-context request cap would be exceeded.");
        if (nextInput > maximumInputTokens) throw new InvalidOperationException("Long-context token-exposure cap would be exceeded.");
        if (nextUsd > maximumUsd) throw new InvalidOperationException("Long-context USD cap would be exceeded.");
        RequestsUsed = nextRequests;
        ReservedInputTokens = nextInput;
        ReservedUsd = nextUsd;
    }

    public void ReserveCountRequest(long inputTokens)
    {
        if (RequestsUsed + 1 > maximumRequests) throw new InvalidOperationException("Long-context request cap would be exceeded by countTokens.");
        if (ReservedInputTokens + inputTokens > maximumInputTokens) throw new InvalidOperationException("Long-context token-exposure cap would be exceeded by countTokens.");
        RequestsUsed++;
        ReservedInputTokens += inputTokens;
    }

    public void ReserveControlRequest()
    {
        if (RequestsUsed + 1 > maximumRequests) throw new InvalidOperationException("Long-context request cap would be exceeded by cleanup.");
        RequestsUsed++;
    }
}

internal sealed record LongCorpus(int TargetTokens, int EstimatedTokens, string SeedText, string Text,
    string EarlyFact, string MiddleFact, string RecentFact, byte[] Hash, string TokenMethod, int CharCount,
    int? MeasuredTokens = null, string? TokenCalibrationMethod = null)
{
    public LongCorpusManifest Manifest => new(TargetTokens, EstimatedTokens, MeasuredTokens, SeedText, CharCount,
        Convert.ToHexString(Hash), TokenMethod, TokenCalibrationMethod);

    public static LongCorpus Create(int targetTokens, int seed, int? requestedChars = null)
    {
        var random = new Random(seed);
        var early = $"ARK-{random.Next(1000, 9999)}";
        var middle = $"MOSS-{random.Next(1000, 9999)}";
        var recent = $"NOVA-{random.Next(1000, 9999)}";
        var chars = requestedChars ?? Math.Max(256, (targetTokens - 256) * 4);
        var builder = new StringBuilder(Math.Min(chars + 2048, 4_000_000));
        builder.AppendLine("SYNTHETIC LONG-CONTEXT CORPUS. Do not use as external facts.");
        builder.Append("EARLY_FACT=").Append(early).AppendLine("; retain this exact value.");
        var templates = new Func<int, string>[]
        {
            i => $"Document {i}: service orbit checks release gates, owner queue, and rollback policy before deployment. Token {i * 17 + seed}.",
            i => $"Code note {i}: parse {{ id, region, status }}; sort by revision; reject unknown enum; preserve the opaque signature. Value {i * 31 + seed}.",
            i => $"Incident {i}: cache warmup, latency percentile, retry budget, and cancellation are recorded separately. Marker {i * 13 + seed}.",
            i => $"Design {i}: stateful continuation transmits a reference while stateless replay transmits the previous semantic steps. Case {i * 19 + seed}.",
            i => $"Test {i}: compare input bytes, output tokens, correctness, timeout, and cleanup. Never mix streaming with blocking samples. Run {i * 23 + seed}.",
        };
        var index = 0;
        var insertedMiddle = false;
        var insertedRecent = false;
        while (builder.Length < chars)
        {
            if (!insertedMiddle && builder.Length >= chars / 2)
            {
                builder.Append("MIDDLE_FACT=").Append(middle).AppendLine("; retain this exact value.");
                insertedMiddle = true;
            }
            if (!insertedRecent && builder.Length >= (chars * 9) / 10)
            {
                builder.Append("RECENT_FACT=").Append(recent).AppendLine("; retain this exact value.");
                insertedRecent = true;
            }
            builder.AppendLine(templates[index % templates.Length](index++));
        }
        if (!insertedMiddle) builder.Append("MIDDLE_FACT=").Append(middle).AppendLine("; retain this exact value.");
        if (!insertedRecent) builder.Append("RECENT_FACT=").Append(recent).AppendLine("; retain this exact value.");
        var text = builder.ToString();
        return new LongCorpus(targetTokens, Math.Max(1, text.Length / 4), seed.ToString(CultureInfo.InvariantCulture),
            text, early, middle, recent, SHA256.HashData(Encoding.UTF8.GetBytes(text)), "4-chars/token local estimate", text.Length);
    }
}

internal sealed record LongCorpusManifest(int TargetTokens, int EstimatedTokens, int? MeasuredTokens,
    string Seed, int CharCount, string Sha256, string EstimateMethod, string? CalibrationMethod);

internal static class LongPrompts
{
    internal static string Setup(LongCorpus corpus) =>
        "The following is synthetic context. Remember the three exact FACT values (EARLY_FACT, MIDDLE_FACT, RECENT_FACT). " +
        "After receiving the corpus, reply only READY.\n\n" + corpus.Text;

    internal static string Continuation(LongCorpus corpus, int index) => index switch
    {
        0 => "Return only the exact value of EARLY_FACT.",
        1 => "Return only the exact value of MIDDLE_FACT.",
        _ => "Return only the exact value of RECENT_FACT.",
    };

    internal static bool Matches(LongCorpus corpus, int turn, string answer, int continuations)
    {
        var expected = turn switch { 0 => "READY", 1 => corpus.EarlyFact, 2 => corpus.MiddleFact, _ => corpus.RecentFact };
        return string.Equals(answer.Trim(), expected, StringComparison.Ordinal);
    }
}

internal sealed record LongRequestObservation(
    int Index, string Api, double HttpMs, double HeadersMs, int Status, long RequestBytes, long ResponseBytes,
    string? RequestId, string? ThinkingLevel, string? Summaries, bool? Store, bool PreviousInteraction,
    bool? LosslessReplay, long? InputTokens, long? CachedTokens, long? OutputTokens, long? ReasoningTokens,
    string? FinishStatus, string? Error = null);
internal sealed record LongSample(string Type, string Arm, string Layer, string Model, int TargetTokens,
    int EstimatedTokens, int? MeasuredTokens, string StoreMode, int Seed, bool Correct, string? Error,
    double TotalMs, long AllocatedBytes, int ActualRequests, int ExpectedRequests, long RequestBytes,
    long ResponseBytes, double CleanupMs, int CleanupAttempts, int CleanupFailures,
    IReadOnlyList<LongRequestObservation> Requests, LongCorpusManifest Corpus);

internal sealed class LongRawState
{
    public readonly JsonArray GenerateContents = [];
    public readonly JsonArray InteractionHistory = [];
    public string? InteractionId;
    public int ModelRequests;

    public string ApplyResponse(bool interactions, JsonObject root, bool stateless)
    {
        ModelRequests++;
        if (interactions)
        {
            InteractionId = root["id"]?.ToString();
            var steps = root["steps"]!.AsArray().OfType<JsonObject>().ToArray();
            if (stateless)
                foreach (var step in steps) InteractionHistory.Add(step.DeepClone());
            var text = string.Concat(steps.SelectMany(s => s["type"]?.ToString() == "model_output"
                ? s["content"]!.AsArray().OfType<JsonObject>().Where(c => c["type"]?.ToString() == "text").Select(c => c["text"]?.ToString() ?? string.Empty)
                : []));
            return text;
        }

        var content = root["candidates"]![0]!["content"]!.AsObject();
        GenerateContents.Add(content.DeepClone());
        return string.Concat(content["parts"]!.AsArray().OfType<JsonObject>()
            .Where(p => p["thought"]?.GetValue<bool>() != true).Select(p => p["text"]?.ToString() ?? string.Empty));
    }
}

internal static class LongNodeHelpers
{
    public static JsonObject LongInteractionInput(string text) => new()
    {
        ["type"] = "user_input",
        ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = text }),
    };

    public static JsonObject LongGenerateUser(string text) => new()
    {
        ["role"] = "user",
        ["parts"] = new JsonArray(new JsonObject { ["text"] = text }),
    };
}

internal sealed class LongWire(HttpMessageHandler transport, List<LongRequestObservation> observations,
    LongBudget budget, string arm, LongOptions options, LongModelCapability capability, CancellationToken runToken)
    : HttpMessageHandler
{
    private readonly HttpMessageInvoker _inner = new(transport, disposeHandler: false);

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(ct, runToken);
        linked.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
        var bodyBytes = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(linked.Token);
        var body = JsonNode.Parse(bodyBytes)!;
        var interactions = arm != "generate";
        var config = body[interactions ? "generation_config" : "generationConfig"];
        var estimatedInput = capability.InputLimit > 0
            ? Math.Max(1, bodyBytes.Length / 4)
            : Math.Max(1, bodyBytes.Length / 4);
        budget.ReserveInference(estimatedInput, options.OutputTokens, cached: false);
        var store = interactions && body["store"] is JsonValue storeValue && storeValue.TryGetValue<bool>(out var stored)
            ? stored : (bool?)null;
        var previous = interactions && body["previous_interaction_id"] is not null;
        bool? losslessReplay = null;
        if (interactions && store == false && observations.Count > 0)
        {
            losslessReplay = body["input"] is JsonArray replay && replay.Descendants().OfType<JsonObject>()
                .Any(o => o["signature"] is JsonValue signature && signature.ToString().StartsWith("opaque-", StringComparison.Ordinal));
        }
        var thinking = interactions ? config?["thinking_level"]?.ToString() : config?["thinkingConfig"]?["thinkingLevel"]?.ToString();
        var summaries = interactions ? config?["thinking_summaries"]?.ToString() :
            config?["thinkingConfig"]?["includeThoughts"]?.GetValue<bool>() == true ? "auto" : "none";
        var stopwatch = Stopwatch.StartNew();
        HttpResponseMessage? response = null;
        double headers = 0;
        try
        {
            response = await _inner.SendAsync(request, linked.Token);
            headers = stopwatch.Elapsed.TotalMilliseconds;
            await response.Content.LoadIntoBufferAsync(linked.Token);
            var elapsed = stopwatch.Elapsed.TotalMilliseconds;
            var raw = await response.Content.ReadAsByteArrayAsync(linked.Token);
            JsonNode? json = null;
            try { json = JsonNode.Parse(raw); } catch (JsonException) { }
            var usage = json?[interactions ? "usage" : "usageMetadata"];
            long? Count(string i, string g) => usage?[interactions ? i : g]?.GetValue<long>();
            observations.Add(new LongRequestObservation(
                observations.Count + 1, arm, elapsed, headers, (int)response.StatusCode, bodyBytes.LongLength, raw.LongLength,
                json?[interactions ? "id" : "responseId"]?.ToString(), thinking, summaries, store, previous, losslessReplay,
                Count("total_input_tokens", "promptTokenCount"), Count("total_cached_tokens", "cachedContentTokenCount"),
                Count("total_output_tokens", "candidatesTokenCount"), Count("total_thought_tokens", "thoughtsTokenCount"),
                interactions ? json?["status"]?.ToString() : json?["candidates"]?[0]?["finishReason"]?.ToString()));
            return response;
        }
        catch (Exception ex)
        {
            observations.Add(new LongRequestObservation(
                observations.Count + 1, arm, stopwatch.Elapsed.TotalMilliseconds, headers,
                (int?)response?.StatusCode ?? 0, bodyBytes.LongLength, 0, null, thinking, summaries,
                store, previous, losslessReplay, null, null, null, null, null, ex.GetType().Name));
            response?.Dispose();
            throw;
        }
    }
}

internal sealed class LongFixture(string arm, LongCorpus corpus) : HttpMessageHandler
{
    private int _request;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var count = ++_request;
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(ct))!;
        var prompt = ExtractPrompt(body);
        var answer = prompt.StartsWith("Return only", StringComparison.Ordinal)
            ? prompt.Contains("EARLY_FACT", StringComparison.Ordinal) ? corpus.EarlyFact
                : prompt.Contains("MIDDLE_FACT", StringComparison.Ordinal) ? corpus.MiddleFact
                : corpus.RecentFact
            : "READY";
        if (arm == "generate")
        {
            var json = new JsonObject
            {
                ["responseId"] = $"g{count}",
                ["candidates"] = new JsonArray(new JsonObject
                {
                    ["index"] = 0,
                    ["finishReason"] = "STOP",
                    ["content"] = new JsonObject { ["role"] = "model", ["parts"] = new JsonArray(new JsonObject { ["text"] = answer }) },
                }),
                ["usageMetadata"] = new JsonObject { ["promptTokenCount"] = corpus.EstimatedTokens, ["candidatesTokenCount"] = 3, ["thoughtsTokenCount"] = 2 },
            };
            return Json(json.ToJsonString());
        }

        var interaction = new JsonObject
        {
            ["id"] = $"i{count}",
            ["model"] = "gemini-probe",
            ["status"] = "completed",
            ["steps"] = new JsonArray(new JsonObject
            {
                ["type"] = "model_output",
                ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = answer }),
                ["signature"] = "opaque-" + count,
            }),
            ["usage"] = new JsonObject { ["total_input_tokens"] = corpus.EstimatedTokens, ["total_output_tokens"] = 3, ["total_thought_tokens"] = 2 },
        };
        return Json(interaction.ToJsonString());
    }

    private static string ExtractPrompt(JsonNode body)
    {
        var texts = body.Descendants().OfType<JsonObject>()
            .Where(o => o["text"] is JsonValue)
            .Select(o => o["text"]!.ToString()).ToArray();
        if (body["input"] is JsonValue value) return value.ToString();
        return texts.LastOrDefault() ?? string.Empty;
    }

    private static HttpResponseMessage Json(string value) => new(HttpStatusCode.OK)
    { Content = new StringContent(value, Encoding.UTF8, "application/json") };
}

internal static class JsonNodeExtensionsForLongContext
{
    internal static IEnumerable<JsonNode> Descendants(this JsonNode node)
    {
        yield return node;
        if (node is JsonObject obj)
        {
            foreach (var item in obj)
                if (item.Value is not null) foreach (var child in item.Value.Descendants()) yield return child;
        }
        else if (node is JsonArray array)
        {
            foreach (var item in array)
                if (item is not null) foreach (var child in item.Descendants()) yield return child;
        }
    }
}
