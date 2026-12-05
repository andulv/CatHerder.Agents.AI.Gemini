using System.Diagnostics;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CatHerder.Agents.AI.Gemini;
using Google.GenAI;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

internal static class TransportMatrix
{
    private static readonly string[] Apis = ["interactions", "generate-content"];
    private static readonly string[] Layers = ["raw", "chat", "agent"];
    private static readonly string[] Scenarios = ["text", "tool", "multi"];
    private const int MaxTurns = 4;
    private const int MaxOutput = 512;
    private const string First = "lookup";
    private const string Second = "lookup_second";
    private const string FirstValue = "violet-42";
    private const string SecondValue = "amber-17";
    private const string Endpoint = "https://generativelanguage.googleapis.com/v1beta/";

    public static async Task<int> RunAsync(string[] args)
    {
        if (args.Contains("--help"))
        {
            Console.WriteLine("Usage: --matrix [--live --max-requests N] [--repeat 1..100] [--scenario text|tool|multi|all] [--thinking low|medium|high] [--summaries auto|none|omit] [--store default|false]");
            return 0;
        }
        string Arg(string name, string fallback)
        {
            var i = Array.IndexOf(args, name);
            return i < 0 ? fallback : args[i + 1];
        }
        var live = args.Contains("--live");
        var repeat = int.Parse(Arg("--repeat", live ? "20" : "2"));
        var maxRequests = int.Parse(Arg("--max-requests", live ? "0" : "10000"));
        var scenario = Arg("--scenario", "all");
        var thinking = Arg("--thinking", "low");
        var summaries = Arg("--summaries", "auto");
        var store = Arg("--store", "default");
        if (repeat is < 1 or > 100 || maxRequests <= 0 ||
            scenario != "all" && !Scenarios.Contains(scenario) ||
            thinking is not ("low" or "medium" or "high") || summaries is not ("auto" or "none" or "omit") ||
            store is not ("default" or "false"))
            throw new ArgumentException("Invalid matrix options. Live mode requires an explicit positive --max-requests.");
        var key = live ? Environment.GetEnvironmentVariable("GOOGLE_API_KEY") : "fixture-key";
        var model = live ? Environment.GetEnvironmentVariable("GEMINI_INTERACTIONS_MODEL") : "gemini-probe";
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(model))
            throw new InvalidOperationException("Set GOOGLE_API_KEY and GEMINI_INTERACTIONS_MODEL.");
        var cells = (from api in Apis from layer in Layers select (Api: api, Layer: layer)).ToArray();
        // Omission is a raw-API experiment only: the current Interactions adapter always emits a summary setting.
        if (summaries == "omit") cells = cells.Where(c => c.Layer == "raw").ToArray();
        var scenarios = scenario == "all" ? Scenarios : [scenario];
        var minimum = repeat * cells.Length * scenarios.Sum(s => s == "text" ? 1 : 2);
        if (maxRequests < minimum)
            throw new ArgumentException($"Request budget is below the minimum of {minimum} for this matrix.");
        var budget = new RequestBudget(maxRequests);
        using var pool = new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(10) };
        var rows = new List<MatrixSample>();
        Write(new { type = "matrix-config", schema = 2, live, model, repeat, scenario, thinking, summaries, store, maxRequests,
            minimum, maximum = repeat * cells.Length * scenarios.Sum(s => s == "text" ? 1 : MaxTurns),
            runtime = Environment.Version.ToString(), sdk = typeof(Client).Assembly.GetName().Version?.ToString(),
            maf = typeof(ChatClientAgent).Assembly.GetName().Version?.ToString(), endpoint = Endpoint });
        foreach (var s in scenarios)
        for (var run = 0; run < repeat; run++)
        {
            // Rotate cell positions; reverse alternating blocks to balance time/order effects.
            for (var position = 0; position < cells.Length; position++)
            {
                var offset = run % cells.Length;
                var index = (offset + (run / cells.Length % 2 == 0 ? position : cells.Length - 1 - position)) % cells.Length;
                var cell = cells[index];
                if (budget.Remaining == 0) goto Finished;
                var sample = await SampleAsync(cell.Api, cell.Layer, s, run + 1, position, live, model, key,
                    thinking, summaries, store, pool, budget);
                rows.Add(sample);
                Write(sample);
            }
        }
        Finished:
        foreach (var group in rows.GroupBy(r => (r.Api, r.Layer, r.Scenario)))
        {
            var good = group.Where(r => r.Correct && r.WireMatched).ToArray();
            Write(new { type = "matrix-summary", group.Key.Api, group.Key.Layer, group.Key.Scenario,
                requested = repeat, attempted = group.Count(), correct = group.Count(r => r.Correct),
                matched = good.Length, medianMs = Quantile(good.Select(r => r.TotalMs), .5),
                p10Ms = Quantile(good.Select(r => r.TotalMs), .1), p90Ms = Quantile(good.Select(r => r.TotalMs), .9),
                medianHttpMs = Quantile(good.Select(r => r.Requests.Sum(q => q.HttpMs)), .5),
                medianOverheadMs = Quantile(good.Select(r => r.TotalMs - r.Requests.Sum(q => q.HttpMs)), .5),
                medianReasoningTokens = Quantile(good.Where(r => r.Requests.All(q => q.ReasoningTokens.HasValue))
                    .Select(r => (double)r.Requests.Sum(q => q.ReasoningTokens!.Value)), .5) });
        }
        foreach (var s in scenarios)
        {
            foreach (var layer in cells.Select(c => c.Layer).Distinct())
                Pair("api", s, "generate-content/" + layer, "interactions/" + layer, rows);
            foreach (var api in Apis)
            {
                Pair("adapter", s, api + "/raw", api + "/chat", rows);
                Pair("agent", s, api + "/chat", api + "/agent", rows);
            }
        }
        Write(new { type = "matrix-end", requests = budget.Used, expectedSamples = repeat * cells.Length * scenarios.Length, actualSamples = rows.Count });
        return rows.Count == repeat * cells.Length * scenarios.Length && rows.All(r => r.Correct && r.WireMatched) ? 0 : 1;
    }

    private static void Pair(string kind, string scenario, string baseline, string candidate, List<MatrixSample> rows)
    {
        var left = rows.Where(r => r.Scenario == scenario && r.Api + "/" + r.Layer == baseline && r.Correct && r.WireMatched);
        var right = rows.Where(r => r.Scenario == scenario && r.Api + "/" + r.Layer == candidate && r.Correct && r.WireMatched);
        var pairs = left.Join(right, r => r.Run, r => r.Run, (a,b) => (a,b))
            .Where(p => p.a.Requests.Count == p.b.Requests.Count).ToArray();
        var differences = pairs.Select(p => p.b.TotalMs - p.a.TotalMs).ToArray();
        var positive = differences.Count(v => v > 0);
        var negative = differences.Count(v => v < 0);
        Write(new { type = "matrix-pair", kind, scenario, baseline, candidate, n = pairs.Length,
            medianDifferenceMs = Quantile(differences, .5), p10DifferenceMs = Quantile(differences, .1),
            p90DifferenceMs = Quantile(differences, .9), candidateSlower = positive, candidateFaster = negative,
            signTestP = SignTest(positive, negative) });
    }

    private static double? Quantile(IEnumerable<double> source, double p)
    {
        var a = source.Order().ToArray();
        if (a.Length == 0) return null;
        var i = (a.Length - 1) * p;
        return a[(int)i] + (a[(int)Math.Ceiling(i)] - a[(int)i]) * (i - (int)i);
    }

    private static double? SignTest(int positive, int negative)
    {
        var n = positive + negative;
        if (n == 0) return null;
        var term = Math.Pow(.5, n);
        var sum = term;
        for (var i = 1; i <= Math.Min(positive, negative); i++)
        {
            term *= (n - i + 1d) / i;
            sum += term;
        }
        return Math.Min(1, 2 * sum);
    }

    private static async Task<MatrixSample> SampleAsync(string api, string layer, string scenario, int run, int position,
        bool live, string model, string key, string thinking, string summaries, string store, HttpMessageHandler pool, RequestBudget budget)
    {
        using var fixture = live ? null : new MatrixFixture(api, scenario);
        using var wire = new MatrixWire((HttpMessageHandler?)fixture ?? pool, budget, api, thinking, summaries, store);
        using var http = new HttpClient(wire, disposeHandler: false) { BaseAddress = new Uri(Endpoint) };
        http.DefaultRequestHeaders.Add("x-goog-api-key", key);
        using var sdk = api == "generate-content" && layer != "raw" ?
            new Client(vertexAI: false, apiKey: key, clientOptions: new Google.GenAI.Types.ClientOptions { HttpClientFactory = () => http }) : null;
        using var chat = layer == "raw" ? null : api == "interactions"
            ? http.AsGeminiInteractionsChatClient(model, new GeminiInteractionsChatClientOptions
            {
                RequestDefaults = new()
                {
                    IncludeThinkingSummaries = summaries == "auto",
                    Store = store == "false" ? false : null,
                },
            })
            : sdk!.AsGeminiGenerateContentChatClient(model);
        var names = ToolNames(scenario);
        var prompt = scenario switch
        {
            "text" => "Reply with exactly: violet-42",
            "tool" => "Call lookup exactly once, then reply with only its value.",
            _ => "Call lookup and lookup_second exactly once each. Reply with their values in that order, separated by |, and no other text.",
        };
        var expected = scenario == "multi" ? FirstValue + "|" + SecondValue : FirstValue;
        var called = new List<string>();
        var toolLock = new object();
        string Execute(string name)
        {
            lock (toolLock) called.Add(name);
            if (!names.Contains(name)) throw new InvalidOperationException("Unexpected tool.");
            return name == First ? FirstValue : SecondValue;
        }
        var tools = names.Select(name => (AITool)AIFunctionFactory.Create(() => Execute(name), name: name,
            description: Description(name))).ToList();
        var options = new ChatOptions
        {
            MaxOutputTokens = MaxOutput,
            Reasoning = new ReasoningOptions { Output = summaries == "auto" ? ReasoningOutput.Summary : ReasoningOutput.None, Effort = thinking switch
            {
                "high" => ReasoningEffort.High, "medium" => ReasoningEffort.Medium, _ => ReasoningEffort.Low,
            } },
            Tools = tools.Count == 0 ? null : tools,
        };
        // No explicit system instructions; agent creation and fresh session are excluded from timing.
        var agent = layer == "agent" ? new ChatClientAgent(chat!, new ChatClientAgentOptions { ChatOptions = options }) : null;
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        var session = agent is null ? null : await agent.CreateSessionAsync(cancellationToken: timeout.Token);
        var clock = Stopwatch.StartNew();
        string? answer = null, error = null;
        try
        {
            answer = layer switch
            {
                "raw" => await RawAsync(http, api, model, prompt, names, Execute, thinking, summaries, store, timeout.Token),
                "chat" => await ChatAsync(chat!, api, prompt, options, Execute, store, timeout.Token),
                _ => (await agent!.RunAsync(prompt, session!, cancellationToken: timeout.Token)).Text,
            };
        }
        catch (Exception ex) { error = ex.GetType().Name; }
        clock.Stop();
        var correct = error is null && answer?.Trim() == expected && called.Order().SequenceEqual(names.Order())
            && wire.Requests.Count >= (names.Length == 0 ? 1 : 2);
        return new MatrixSample("matrix-sample", api, layer, scenario, run, position, correct,
            wire.Requests.Count > 0 && wire.Requests.All(q => q.SettingsMatched && q.Status is >= 200 and < 300),
            clock.Elapsed.TotalMilliseconds, called.Count, error, wire.Requests.ToArray());
    }

    private static string[] ToolNames(string scenario) => scenario switch
    {
        "text" => [], "tool" => [First], _ => [First, Second],
    };
    private static string Description(string name) => name == First
        ? "Returns the first synthetic test value." : "Returns the second synthetic test value.";

    private static async Task<string> ChatAsync(IChatClient client, string api, string prompt, ChatOptions options,
        Func<string,string> execute, string store, CancellationToken ct)
    {
        var messages = new List<ChatMessage> { new(ChatRole.User, prompt) };
        for (var turn = 0; turn < MaxTurns; turn++)
        {
            var response = await client.GetResponseAsync(messages, options, ct);
            var calls = response.Messages.SelectMany(m => m.Contents).OfType<FunctionCallContent>().ToArray();
            if (calls.Length == 0) return response.Text;
            var results = calls.Select(call => (AIContent)new FunctionResultContent(call.CallId, execute(call.Name))
            {
                AdditionalProperties = new() { ["name"] = call.Name },
            }).ToList();
            if (api == "interactions" && store == "default")
            {
                options.ConversationId = response.ConversationId ?? throw new InvalidOperationException("No interaction ID.");
                messages.Clear();
            }
            else messages.AddRange(response.Messages);
            messages.Add(new ChatMessage(ChatRole.Tool, results));
        }
        throw new InvalidOperationException("Tool loop exceeded limit.");
    }

    private static async Task<string> RawAsync(HttpClient http, string api, string model, string prompt, string[] names,
        Func<string,string> execute, string thinking, string summaries, string store, CancellationToken ct)
    {
        var interactions = api == "interactions";
        var config = interactions ? new JsonObject { ["thinking_level"] = thinking, ["max_output_tokens"] = MaxOutput }
            : new JsonObject { ["maxOutputTokens"] = MaxOutput, ["thinkingConfig"] = new JsonObject { ["thinkingLevel"] = thinking.ToUpperInvariant() } };
        if (summaries != "omit")
        {
            if (interactions) config["thinking_summaries"] = summaries;
            else config["thinkingConfig"]!["includeThoughts"] = summaries == "auto";
        }
        var declarations = new JsonArray(names.Select(name =>
        {
            var d = new JsonObject { ["name"] = name, ["description"] = Description(name),
                ["parameters"] = new JsonObject { ["type"] = "object", ["properties"] = new JsonObject() } };
            if (interactions) d["type"] = "function";
            return (JsonNode)d;
        }).ToArray());
        var contents = new JsonArray(new JsonObject { ["role"] = "user", ["parts"] = new JsonArray(new JsonObject { ["text"] = prompt }) });
        JsonNode input = JsonValue.Create(prompt)!;
        string? previous = null;
        var statelessHistory = new JsonArray(new JsonObject
        {
            ["type"] = "user_input",
            ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = prompt }),
        });
        for (var turn = 0; turn < MaxTurns; turn++)
        {
            JsonObject body;
            if (interactions)
            {
                body = new() { ["model"] = model, ["input"] = input.DeepClone(), ["generation_config"] = config.DeepClone() };
                if (store == "false") body["store"] = false;
                if (previous is not null) body["previous_interaction_id"] = previous;
                if (names.Length > 0) body["tools"] = declarations.DeepClone();
            }
            else
            {
                body = new() { ["contents"] = contents.DeepClone(), ["generationConfig"] = config.DeepClone() };
                if (names.Length > 0) body["tools"] = new JsonArray(new JsonObject { ["functionDeclarations"] = declarations.DeepClone() });
            }
            using var request = new HttpRequestMessage(HttpMethod.Post,
                interactions ? "interactions" : $"models/{Uri.EscapeDataString(model)}:generateContent")
            { Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json") };
            if (interactions) request.Headers.Add("Api-Revision", "2026-05-20");
            using var response = await http.SendAsync(request, ct);
            response.EnsureSuccessStatusCode();
            var root = JsonNode.Parse(await response.Content.ReadAsStringAsync(ct))!.AsObject();
            if (interactions)
            {
                var steps = root["steps"]!.AsArray();
                var originalSteps = steps.OfType<JsonObject>().ToArray();
                var blocks = originalSteps.SelectMany(s => s["type"]?.ToString() == "model_output"
                    ? s["content"]!.AsArray().OfType<JsonObject>() : new[] { s }).ToArray();
                var calls = blocks.Where(s => s["type"]?.ToString() == "function_call").ToArray();
                if (calls.Length == 0)
                {
                    if (root["status"]?.ToString() != "completed") throw new InvalidOperationException("Incomplete interaction.");
                    return string.Concat(blocks.Where(b => b["type"]?.ToString() == "text").Select(b => b["text"]?.ToString()));
                }
                if (store == "false")
                {
                    previous = null;
                    // Stateless replay is lossless: keep every original model step (including
                    // thought/function signatures), then append local results. Replaying calls alone
                    // is rejected by the API on the next request.
                    foreach (var step in originalSteps) statelessHistory.Add(step.DeepClone());
                    foreach (var call in calls)
                    {
                        statelessHistory.Add(new JsonObject
                        {
                            ["type"] = "function_result", ["call_id"] = call["id"]!.ToString(), ["name"] = call["name"]!.ToString(),
                            ["result"] = execute(call["name"]!.ToString()),
                        });
                    }
                    previous = null;
                    input = statelessHistory.DeepClone();
                }
                else
                {
                    previous = root["id"]?.ToString() ?? throw new InvalidOperationException("No interaction ID.");
                    input = new JsonArray(calls.Select(c => (JsonNode)new JsonObject
                    {
                        ["type"] = "function_result", ["call_id"] = c["id"]!.ToString(), ["name"] = c["name"]!.ToString(),
                        ["result"] = execute(c["name"]!.ToString()),
                    }).ToArray());
                }
            }
            else
            {
                var candidate = root["candidates"]![0]!;
                var content = candidate["content"]!;
                var parts = content["parts"]!.AsArray();
                var calls = parts.Where(p => p?["functionCall"] is not null).Select(p => p!["functionCall"]!).ToArray();
                if (calls.Length == 0)
                {
                    if (candidate["finishReason"]?.ToString() != "STOP") throw new InvalidOperationException("Incomplete generation.");
                    return string.Concat(parts.Where(p => p?["thought"]?.GetValue<bool>() != true).Select(p => p?["text"]?.ToString()));
                }
                // Preserve every model part, including opaque thought signatures.
                contents.Add(content.DeepClone());
                var resultParts = new JsonArray(calls.Select(c =>
                {
                    var result = new JsonObject { ["name"] = c["name"]!.ToString(),
                        ["response"] = new JsonObject { ["result"] = execute(c["name"]!.ToString()) } };
                    if (c["id"] is not null) result["id"] = c["id"]!.DeepClone();
                    return (JsonNode)new JsonObject { ["functionResponse"] = result };
                }).ToArray());
                contents.Add(new JsonObject { ["role"] = "user", ["parts"] = resultParts });
            }
        }
        throw new InvalidOperationException("Tool loop exceeded limit.");
    }

    private static void Write<T>(T value) => Console.WriteLine(JsonSerializer.Serialize(value));
}

internal sealed record MatrixSample(string Type, string Api, string Layer, string Scenario, int Run, int Position,
    bool Correct, bool WireMatched, double TotalMs, int ToolCalls, string? Error, IReadOnlyList<MatrixRequest> Requests);
internal sealed record MatrixRequest(int Index, double HttpMs, double HeadersMs, int Status, int RequestBytes, int ResponseBytes,
    string? RequestId, string? Thinking, string? Summaries, bool? Store, int? MaxOutputTokens, bool SettingsMatched,
    long? InputTokens, long? OutputTokens, long? ReasoningTokens, long? CachedTokens, string? FinishStatus);

internal sealed class RequestBudget(int maximum)
{
    public int Used { get; private set; }
    public int Remaining => maximum - Used;
    public void Take()
    {
        if (Remaining <= 0) throw new InvalidOperationException("HTTP request budget exhausted.");
        Used++;
    }
}

// Measure full non-streaming HTTP response time, with the same handler for all six paths.
// Do not retain bodies, credentials, signatures or prompts in reports.
internal sealed class MatrixWire(HttpMessageHandler transport, RequestBudget budget, string api, string thinking, string summaries, string store)
    : HttpMessageHandler
{
    private readonly HttpMessageInvoker _inner = new(transport, disposeHandler: false);
    public List<MatrixRequest> Requests { get; } = [];
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (Requests.Count >= 4) throw new InvalidOperationException("Per-sample request limit reached.");
        budget.Take();
        var bytes = await request.Content!.ReadAsByteArrayAsync(ct);
        var body = JsonNode.Parse(bytes)!;
        var interactions = api == "interactions";
        var cfg = body[interactions ? "generation_config" : "generationConfig"];
        var actualThinking = (interactions ? cfg?["thinking_level"] : cfg?["thinkingConfig"]?["thinkingLevel"])?.ToString()?.ToLowerInvariant();
        var actualSummaries = interactions ? cfg?["thinking_summaries"]?.ToString() :
            cfg?["thinkingConfig"]?["includeThoughts"]?.GetValue<bool>() switch { true => "auto", false => "none", _ => null };
        var actualMax = cfg?[interactions ? "max_output_tokens" : "maxOutputTokens"]?.GetValue<int>();
        var actualStore = interactions && body["store"] is JsonValue storeValue &&
            storeValue.TryGetValue<bool>(out var storeBoolean) ? (bool?)storeBoolean : null;
        var expectedStore = api == "interactions" && store == "false" ? (bool?)false : null;
        // Missing summaries are distinct from an explicit false/none. Missing store means the
        // provider default; false is the controlled stateless request.
        var matched = actualThinking == thinking && actualMax == 512 && actualStore == expectedStore &&
            actualSummaries == (summaries == "omit" ? null : summaries);
        var clock = Stopwatch.StartNew();
        HttpResponseMessage? response = null;
        double headers = 0;
        try
        {
            response = await _inner.SendAsync(request, ct);
            headers = clock.Elapsed.TotalMilliseconds;
            await response.Content.LoadIntoBufferAsync(ct);
            var ms = clock.Elapsed.TotalMilliseconds;
            var raw = await response.Content.ReadAsByteArrayAsync(ct);
            JsonNode? json = null;
            try { json = JsonNode.Parse(raw); } catch (JsonException) { }
            var usage = json?[interactions ? "usage" : "usageMetadata"];
            long? Count(string i, string g) => usage?[interactions ? i : g]?.GetValue<long>();
            Requests.Add(new(Requests.Count + 1, ms, headers, (int)response.StatusCode, bytes.Length, raw.Length,
                json?[interactions ? "id" : "responseId"]?.ToString(), actualThinking, actualSummaries, actualStore, actualMax, matched,
                Count("total_input_tokens","promptTokenCount"), Count("total_output_tokens","candidatesTokenCount"),
                Count("total_thought_tokens","thoughtsTokenCount"), Count("total_cached_tokens","cachedContentTokenCount"),
                interactions ? json?["status"]?.ToString() : (json?["candidates"] as JsonArray)?.FirstOrDefault()?["finishReason"]?.ToString()));
            return response;
        }
        catch
        {
            Requests.Add(new(Requests.Count + 1, clock.Elapsed.TotalMilliseconds, headers, (int?)response?.StatusCode ?? 0,
                bytes.Length, 0, null, actualThinking, actualSummaries, actualStore, actualMax, false, null, null, null, null, null));
            response?.Dispose();
            throw;
        }
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) _inner.Dispose();
        base.Dispose(disposing);
    }
}

internal sealed class MatrixFixture(string api, string scenario) : HttpMessageHandler
{
    private int _calls;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        await Task.Delay(5, ct);
        var first = ++_calls == 1 && scenario != "text";
        var names = scenario == "multi" ? new[] { "lookup", "lookup_second" } : ["lookup"];
        var answer = scenario == "multi" ? "violet-42|amber-17" : "violet-42";
        string json;
        if (api == "interactions")
        {
            var steps = first ? new JsonArray(names.Select((name,i) => (JsonNode)new JsonObject
                { ["type"] = "function_call", ["id"] = $"c{i}", ["name"] = name, ["arguments"] = new JsonObject() }).ToArray())
                : new JsonArray(new JsonObject { ["type"] = "model_output", ["content"] = new JsonArray(new JsonObject { ["type"] = "text", ["text"] = answer }) });
            json = new JsonObject { ["id"] = $"i{_calls}", ["status"] = first ? "requires_action" : "completed",
                ["steps"] = steps, ["usage"] = new JsonObject { ["total_input_tokens"] = 20, ["total_output_tokens"] = 3, ["total_thought_tokens"] = 2 } }.ToJsonString();
        }
        else
        {
            var parts = first ? new JsonArray(names.Select(name => (JsonNode)new JsonObject
                { ["functionCall"] = new JsonObject { ["name"] = name, ["args"] = new JsonObject() } }).ToArray())
                : new JsonArray(new JsonObject { ["text"] = answer });
            json = new JsonObject { ["responseId"] = $"g{_calls}", ["candidates"] = new JsonArray(new JsonObject
                { ["index"] = 0, ["finishReason"] = "STOP", ["content"] = new JsonObject { ["role"] = "model", ["parts"] = parts } }),
                ["usageMetadata"] = new JsonObject { ["promptTokenCount"] = 20, ["candidatesTokenCount"] = 3, ["thoughtsTokenCount"] = 2 } }.ToJsonString();
        }
        return new(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
    }
}
