# CatHerder.Agents.AI.Gemini

[![Build, test and pack](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/workflows/test.yml/badge.svg)](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/workflows/test.yml)

`CatHerder.Agents.AI.Gemini` provides a Microsoft Agent Framework / `Microsoft.Extensions.AI` `IChatClient` implementation for the Google Gemini Interactions API.

This package is preview-quality. Interactions remains the default path. Supplemental official Google.GenAI adapters expose GenerateContent and hosted files without replacing Interactions.

## Quick Start

```csharp
using CatHerder.Agents.AI.Gemini;
using Microsoft.Extensions.AI;

IChatClient client = GeminiInteractionsChatClientExtensions.CreateGeminiInteractionsChatClient(
    apiKey: Environment.GetEnvironmentVariable("GOOGLE_API_KEY")!,
    modelId: "gemini-3.1-pro-preview");

var response = await client.GetResponseAsync([
    new ChatMessage(ChatRole.User, "Write one sentence about Bergen.")
]);

Console.WriteLine(response.Text);
```

## Supplemental official Google.GenAI adapters

These APIs wrap the official SDK, not the Interactions API. Use the same
`IChatClient` and MAF abstractions with a separate provider transport.

```csharp
using CatHerder.Agents.AI.Gemini;
using Microsoft.Extensions.AI;

using var chat = GeminiGenerateContentChatClientExtensions.CreateGeminiGenerateContentChatClient(
    Environment.GetEnvironmentVariable("GOOGLE_API_KEY")!,
    "gemini-3.8-flash");
var response = await chat.GetResponseAsync([new ChatMessage(ChatRole.User, "Say hello.")]);
```

To reuse an SDK client (including a caller-configured Vertex client for chat):

```csharp
using var sdk = new Google.GenAI.Client(apiKey: apiKey, vertexAI: false);
using var chat = sdk.AsGeminiGenerateContentChatClient(modelId);
```

The factory owns its SDK client. Extensions over a caller-provided Client borrow
it by default; use `disposeClient: true` only to transfer ownership.
Extensions over Models and Files always borrow their parent client.

Hosted-file operations use MEAI's experimental `IHostedFileClient` contract
(diagnostic MEAI001) and the official SDK. Opt in explicitly in your code.
For example, inside a method annotated `[Experimental("MEAI001")]`:

```csharp
using var files = sdk.AsGeminiHostedFileClient();
using var data = File.OpenRead("document.pdf");
var uploaded = await files.UploadAsync(data, "application/pdf", "document.pdf");
var info = await files.GetFileInfoAsync(uploaded.FileId);
await files.DeleteAsync(uploaded.FileId);
```

The adapter also exposes list and download operations. The provider can restrict
download by file type and authentication. Hosted Files require the Developer API,
not Vertex. Do not send hosted-file IDs to the Interactions client: its inline-media
policy is unchanged. GenerateContent retains SDK request mapping, errors, streaming
and disposal semantics. It does not implement server-side Interactions IDs.
See the [parity matrix](.catherder/plans/plan070-official-google-genai-adapters/data/adapter-parity-matrix.md)
for known differences and unverified parity.

## ChatClientAgent

```csharp
using CatHerder.Agents.AI.Gemini;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;

var chatClient = GeminiInteractionsChatClientExtensions.CreateGeminiInteractionsChatClient(
    Environment.GetEnvironmentVariable("GOOGLE_API_KEY")!,
    "gemini-3.1-pro-preview");

var agent = chatClient.AsAIAgent(
    instructions: "You are a concise assistant.",
    name: "GeminiAssistant");
```

The standard `AsAIAgent` extension comes from MAF. For a custom `clientFactory`,
use `chatClient.AsGeminiAIAgent(...)`. The previous Gemini `AsAIAgent` overloads
remain available as static methods on `GeminiInteractionsChatClientExtensions`.
This avoids ambiguous extension resolution when both namespaces are imported.

## Streaming

```csharp
await foreach (var update in client.GetStreamingResponseAsync([
    new ChatMessage(ChatRole.User, "Stream a short answer.")
]))
{
    Console.Write(update.Text);
}
```

## Streaming content and finish reasons

The Interactions adapter preserves model text exactly, including whitespace,
and keeps text, reasoning, images and tool records in their original order.
Local function calls are emitted only once at a completed step (or a compatible
`requires_action` terminal event). Partial argument fragments are not executable.
Duplicate call IDs, conflicting call identities and late argument changes are
protocol errors. Duplicate stop/terminal events do not repeat calls or usage.

Length and content-filter termination use MEAI's `ChatFinishReason`.
The adapter does not append a synthetic truncation warning to model text,
including structured JSON output. The host may display a separate status indicator.
An unfinished call at a length or content-filter terminal is not executable.

## Failure handling

Provider-reported interaction failures throw `GeminiApiException`, including errors
inside a successful HTTP response or established SSE stream. Such errors have no HTTP
error status; inspect `ProviderCode`, `ProviderStatus` and `ResponseBody`. A stream
without a terminal interaction event throws `GeminiProtocolException`. Updates already
yielded remain with the caller. Client cancellation propagates as cancellation.

## Built-In Tools

Server-side tools are requested per call through `ChatOptions.Tools`, the same way as with the
official MEAI adapters (OpenAI, Anthropic, Google.GenAI):

| Tool | Gemini tool type |
|---|---|
| `HostedWebSearchTool` | `google_search` |
| `HostedCodeInterpreterTool` | `code_execution` |
| `GeminiBuiltInTool.UrlContext` | `url_context` |
| `GeminiBuiltInTool.GoogleMaps` | `google_maps` |

```csharp
var response = await client.GetResponseAsync(
    [new ChatMessage(ChatRole.User, "Search the web and compute the answer in Python.")],
    new ChatOptions { Tools = [new HostedWebSearchTool(), new HostedCodeInterpreterTool(), GeminiBuiltInTool.UrlContext] });
```

Other `AITool` types that are not `AIFunctionDeclaration` throw `NotSupportedException`.
Built-in tool activity uses MEAI hosted-tool content: `WebSearchToolCallContent` /
`WebSearchToolResultContent`, `CodeInterpreterToolCallContent` /
`CodeInterpreterToolResultContent`, and the base `ToolCallContent` /
`ToolResultContent` for other Gemini tools. The IDs pair calls and results.
Additional properties preserve the provider's arguments, result and other metadata;
search outputs contain source URIs and titles when available. Code execution input
uses source-code data and its output uses text or error content.

This is a breaking change from the old informational function-content representation.
Only local functions use `FunctionCallContent` and `FunctionResultContent`.
Previously persisted conversations with the old hosted function records may need
migration by the host. The client explicitly omits hosted tool records from
assistant-history replay (including records from other providers). Tool-role
messages must contain local function results only. The live server-side tool
history is owned by Gemini.

## Continued Function Results

Gemini requires a function name on each function result, including when a
request continues a server-side conversation using `ChatOptions.ConversationId`.
If the matching function call is not included in the request, set the name on
the result:

```csharp
var result = new FunctionResultContent("call-id", "tool result")
{
    AdditionalProperties = new AdditionalPropertiesDictionary
    {
        ["name"] = "get_weather",
    },
};
```

Persist this metadata with the conversation. String-valued JSON metadata from
reloaded messages is supported. The aliases `function_name` and
`functionName` are also accepted. The client first checks the active MAF
session map, then the request transcript, then result metadata. The session
map is an optimization, not a requirement. Missing or invalid names throw
before sending the request.

## Multimodal Input

User messages can include image, PDF, and audio content as `DataContent` (inline bytes) or
`UriContent` (a URI). These map to the corresponding Interactions content parts:

| MEAI content | Media types | Interactions part |
|---|---|---|
| `DataContent` / `UriContent` | `image/*` | `image` (inline `data` or `uri`) |
| `DataContent` / `UriContent` | `application/pdf` | `document` (inline `data` or `uri`) |
| `DataContent` / `UriContent` | `audio/*` | `audio` (inline `data` or `uri`) |

```csharp
var response = await client.GetResponseAsync([
    new ChatMessage(ChatRole.User, [
        new TextContent("Transcribe or describe this audio."),
        new DataContent(File.ReadAllBytes("clip.wav"), "audio/wav"),
    ]),
]);
```

The media type is passed through as-is (e.g. `audio/wav`, `audio/mp3`); which formats the
API accepts is documented by Google (wav, mp3, aiff, aac, ogg, flac on the Interactions
API audio page). Audio is input-only; model audio output is not mapped.

The same mapping applies to media in assistant turns (sent as `model_output`).
`function_result` carries only text and image parts, so PDF and audio returned by a function
are sent as a `user_input` step right after the function results, and the result text points
to it.

Unsupported media and input content throw `NotSupportedException` before sending a
request. Assistant reasoning, usage and hosted-tool observations are explicitly omitted
from replay. Input echoes and previously submitted function results in a provider
response are also omitted. Unknown model output or output-bearing SSE events throw
`GeminiProtocolException`; unknown lifecycle-only interaction events are logged as warnings.
Non-streaming and streaming thought summaries use `TextReasoningContent`; encrypted
signatures are preserved as protected data, not replayed.

### Inline request size

The client does not limit the request size; the API decides. Google documents 100 MB per
inline request (https://ai.google.dev/gemini-api/docs/file-input-methods); a live check on
2026-10-04 accepted a 266 MB request with inline MP3 audio.

## Integration Tests

Live tests are skipped unless `GOOGLE_API_KEY` and `GEMINI_INTERACTIONS_MODEL` are set.

```bash
GOOGLE_API_KEY=... GEMINI_INTERACTIONS_MODEL=gemini-3.1-flash-lite-preview \
  dotnet test tests/CatHerder.Agents.AI.Gemini.IntegrationTests
```

Optional:

- `GEMINI_INTERACTIONS_BASE_URL` overrides the default endpoint.
- `GEMINI_INTERACTIONS_ENABLE_BUILTIN_TOOLS=true` enables built-in tool smoke tests.

### Optional consumer capability probes

The existing live suite requires the API key and text model. The new probes
also require their own environment variable. Run them individually to control
cost. Use only synthetic data.

| Environment variable | Probe |
|---|---|
| `GEMINI_LIVE_SERVICE_TIER=standard` (or priority/flex) | One text request; compare the requested tier with the reported tier. |
| `GEMINI_LIVE_CACHE_PROBE=true` | Two requests with a stable synthetic prefix; report token counts, without assuming a cache hit. |
| `GEMINI_LIVE_IMAGE_MODEL=<image-capable model ID>` | One streamed image generation and one non-streamed edit. |
| `GEMINI_LIVE_BACKGROUND_PROBE=true` | Start, poll, map and delete one stored background interaction. |

For example, with credentials already in the environment:

```sh
GEMINI_LIVE_SERVICE_TIER=standard dotnet test tests/CatHerder.Agents.AI.Gemini.IntegrationTests \
  --filter FullyQualifiedName~RequestedServiceTierIsReported
```

Run the cache probe with the detailed console logger to view counts. Unsupported
models or absent response fields require investigation; a mock test does not
establish live support. No probe runs in default CI.

## Chat options

The Interactions client maps temperature, maximum output tokens, top-p, top-k,
stop sequences, seed and reasoning effort to `generation_config`. Reasoning
summaries are requested automatically. A typed reasoning effort takes precedence
over the documented `reasoning.effort` and `reasoning.enabled` extension values.

`ChatToolMode.Auto`, `None` and `RequireAny` map to `auto`, `none` and `any`.
`RequireSpecific(name)` maps to the `allowed_tools` form with mode `any`.
Explicit frequency or presence penalties and `AllowMultipleToolCalls = false`
throw `NotSupportedException`. True or unset preserves the provider default.
The provider determines whether a model accepts each option. Live verification of
seed and tool choice requires an API key and compatible model.

### Provider-specific options

Use client defaults and optional per-request overrides:

```csharp
var defaults = new GeminiInteractionsChatClientOptions
{
    RequestDefaults = new() { IncludeThinkingSummaries = false }
};
using var client = httpClient.AsGeminiInteractionsChatClient(modelId, defaults);
var options = new ChatOptions
{
    AdditionalProperties = new()
    {
        [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
            new GeminiInteractionsRequestOptions { IncludeThinkingSummaries = true }
    }
};
```

The per-request value overrides the client default. An unset value preserves
the default. Standard MEAI options map independently. Persisted JSON objects
are accepted; unknown fields and invalid values are rejected before HTTP.
Arbitrary `RawRepresentationFactory` objects are not supported by this adapter:
use the typed extension contract instead. Raw provider responses and emitted
SSE payloads are available through `RawRepresentation`; do not log or persist
those objects indiscriminately.

### Service tiers and image output

Set optional settings in `GeminiInteractionsRequestOptions`:

```csharp
var options = new ChatOptions
{
    AdditionalProperties = new()
    {
        [GeminiInteractionsRequestOptions.AdditionalPropertiesKey] =
            new GeminiInteractionsRequestOptions
            {
                ServiceTier = "priority",
                // For a separate image-model request, set ImageOutput instead.
            },
    },
};
```

Select these options independently and only for compatible models. Omit the tier
to retain the provider default; no paid upgrade or fallback is automatic.
For ordinary image generation use an image-capable model with
`ImageOutput = new() { MimeType = "image/png", AspectRatio = "16:9", ImageSize = "1K" }`.
Omit the tier unless the image model supports it. Set IncludeText to true for mixed text and image output.
Use normal image input for editing. Read generated images as MEAI DataContent.
Image output is incompatible with structured JSON output. Settings have offline
wire coverage; live model and streaming-image acceptance require validation.

### Cache usage

Read `ChatResponse.Usage.CachedInputTokenCount` (also available in aggregated
streaming responses). This maps the provider's total_cached_tokens field.
An absent value is unknown, not zero. Do not infer a billing discount from this
field alone. Keep stable instructions and tool definitions before changing input
when practical; implicit cache hits are provider-controlled. No explicit cache
resource management is added.

### Conversation state

The default continues to use server-managed history and `ConversationId`.
Set `Store = true` to explicitly request storage. Set `Store = false` to use
client-managed history:

```csharp
using var client = httpClient.AsGeminiInteractionsChatClient(modelId,
    new GeminiInteractionsChatClientOptions
    {
        RequestDefaults = new() { Store = false }
    });
var user = new ChatMessage(ChatRole.User, "Remember that my test value is 42.");
var first = await client.GetResponseAsync([user]);
var second = await client.GetResponseAsync([
    user, .. first.Messages, new ChatMessage(ChatRole.User, "What is the test value?")
]);
```

Retain the entire transcript, including each assistant message's
`gemini.interactions.replay` additional property. It contains versioned original
model steps and opaque provider signatures. MEAI JSON serialization preserves it.
Do not edit or discard the envelope or substitute display summaries for it.
The host must trust its stored history; the envelope is not cryptographically
authenticated by the adapter. Do not log opaque signatures.

Stateless requests use `store: false`, do not accept ConversationId, and return
ResponseId without ConversationId. Both normal and streaming paths preserve
documented text/image, text thought summaries/signatures, local function calls
and supported hosted steps. Streaming assembles complete original steps from SSE;
missing boundaries, ambiguous fields and unsupported delta types fail explicitly.
An unfinished/truncated step without a complete replay representation cannot be
continued losslessly. No automatic state-mode fallback or retry is performed.
Start a new conversation to switch modes or models; existing stateful transcripts
without original replay envelopes cannot be converted automatically.

Ordinary standard MEAI function invocation and MAF tool loops are verified
offline in both modes. The provider does not use the MAF name map in stateless
mode; function-result names resolve from earlier original calls. Live model
acceptance remains credential-gated. Additional citation/media delta forms may
need support in later plans.

### MEAI invocation, DI and telemetry

In a direct MEAI application, use `GeminiFunctionInvokingChatClient` instead of
the standard function-invoking middleware when the provider stores the conversation.
It preserves the function name on generated result content. For MAF, the existing
session name-map compatibility bridge remains supported. For a manually invoked
tool, put the function name in `FunctionResultContent.AdditionalProperties["name"]`.
Portable middleware has verified ordinary local invocation; approval-specific
MEAI invocation paths require separate verification.

Use standard MEAI DI and telemetry. Install the host's compatible
Microsoft.Extensions.Http package for IHttpClientFactory:

```csharp
services.AddHttpClient("gemini", http =>
{
    http.BaseAddress = new Uri("https://generativelanguage.googleapis.com/v1beta/");
    http.DefaultRequestHeaders.Add("x-goog-api-key", apiKey);
});
services.AddChatClient(sp =>
    sp.GetRequiredService<IHttpClientFactory>().CreateClient("gemini")
        .AsGeminiInteractionsChatClient(modelId, disposeHttpClient: true))
    .Use(inner => new GeminiFunctionInvokingChatClient(inner))
    .UseOpenTelemetry();
```

Do not add another function-invoking middleware to that pipeline. For a MAF
agent, omit the portable wrapper if MAF owns invocation. The factory-created
HTTP client is disposed by the adapter; its pooled handler is owned by the
factory. The existing overload borrows the caller's HttpClient.

Both HTTP response paths expose provider metadata through GeminiApiException.
GeminiSseNegotiationException remains a distinct subtype for negotiation
failures. Catch the subtype before its base if needed. The provider does not
automatically retry. Raw HTTP error bodies are available on the exception,
not written into default adapter logs. Do not enable sensitive telemetry
content in production without explicit host policy.

### Streaming progress and latency

Set `GeminiInteractionsChatClientOptions.ProgressWriter` to a bounded
`ChannelWriter<GeminiInteractionProgress>`. Alternatively set the transient
per-request `ChatOptions.AdditionalProperties[GeminiInteractionProgress.WriterKey]`.
Drain the channel concurrently. Use AllowSynchronousContinuations=false and a
drop policy. Progress is best-effort, separate from model content, and contains
no prompt, argument or result bodies. The caller owns channel completion.
Use actual complete function-call content for tool invocation, not progress.

Run `dotnet run --project benchmarks/GeminiLatencyBenchmarks -- --help` for the
offline comparison and explicit credential-gated live mode. Synthetic results
are fixture baselines, not live throughput measurements. See
[latency evidence and host handoff](.catherder/plans/plan074-streaming-progress-latency-benchmarks/data/latency-evidence.md).

### Citation and usage metadata

Non-streaming text carries MEAI CitationAnnotation objects and raw annotation JSON.
Streaming retains delayed annotations in the assistant message's durable
`gemini.interactions.annotations` property. After standard MEAI aggregation,
call `message.ApplyGeminiAnnotations()` to restore citations to text blocks.
Ambiguous late ranges remain unbound metadata; invalid UTF-8 boundaries do not
produce invented spans. The host must preserve original text for restoration.
Usage includes provider totals, 64-bit counts, modality and grounding breakdowns
in AdditionalCounts (the pinned MEAI modality properties are experimental). Do not sum these
breakdowns into provider totals. Live acceptance is unverified.

### Hosted files and video input

Use the official hosted-file adapter to upload a file, wait for the Google
Files API to report it ready, then send the returned HostedFileContent in a user
message. Valid Google `files/{id}` names and MIME types map to canonical Developer
API references, also after serialization. The caller owns the file, its project
and expiry (standard uploads expire after 48 hours), and explicit deletion.
Chat never uploads, downloads or deletes a referenced file automatically.

Inline and URI video use documented video MIME types. Set
`content.AdditionalProperties[GeminiMediaOptions.ResolutionKey]` to low, medium,
high or ultra_high for image, document or video input; document resolution is
applicable to page-image processing. Model, MIME, size and duration constraints
remain provider-enforced. Hosted references and video function-result content
are not supported in tool results; send a separately authorized user input.
Live upload/use/delete is credential-gated and unverified.

### Stored interaction lifecycle and background recovery

Use a separate lifecycle client; the ordinary IChatClient request behavior does
not change. Create it over the same authorized HTTP configuration, or use
`CreateGeminiInteractionLifecycleClient(apiKey, modelId)`.

```csharp
using var lifecycle = httpClient.AsGeminiInteractionLifecycleClient(modelId);
var started = await lifecycle.StartBackgroundAsync(
    [new ChatMessage(ChatRole.User, "Summarize the supplied information.")],
    new ChatOptions { MaxOutputTokens = 1024 }, cancellationToken);
var result = await lifecycle.WaitAsync(started.Id,
    TimeSpan.FromSeconds(5), TimeSpan.FromMinutes(2), cancellationToken);
```

Save the returned ID immediately. Polling stops on completion, failure, cancellation,
incomplete output, required client action or required continuation. Failed resources
retain their provider details and cumulative usage. A local timeout or cancellation
does not cancel server execution. Call CancelAsync or DeleteAsync explicitly when
authorized. The provider enforces project authorization; the host must scope IDs
to its own users.

For supported stored background model streams, enumerate
StreamBackgroundEventsAsync with the interaction ID, last committed event ID and
previously processed event IDs for that interaction. Commit an event ID only after
processing its payload successfully. Preserve checkpoints and processed IDs durably
if recovery must survive a process restart. Reconnect explicitly after a disconnect;
the client never resubmits the inference. Events without IDs may repeat as control
events; do not use them as checkpoints or sum cumulative usage. Use GetAsync for
authoritative final state and usage. Call snapshot.ToChatResponse() on a completed
snapshot to reuse the normal MEAI response mapper without another request. Treat
any historical hosted-tool records as observations, not new execution instructions.
Conversion rejects snapshots with local function calls; inspect RawRepresentation instead. Raw deltas are not executable function calls.
Data events without durable IDs fail explicitly rather than risk duplicate output.
This API does not implement managed agents, foreground stream recovery or
long-decode continuation-token submission. Live background model compatibility
is not verified.

## Build, package and compatibility

Standalone builds target .NET 11 and pin Microsoft.Agents.AI 1.28.0 and
Google.GenAI 2.2.0 in Directory.Packages.props. When included as a submodule,
the parent repository's central package versions are used. Compatibility with
other parent versions must be checked separately.

```bash
bash scripts/verify-package.sh
```

This builds the solution, runs the offline unit suite, packs the current version
and installs the resulting package in a new consumer outside the source tree.
NuGet restore uses package feeds; no live Gemini API credentials or calls are required.
The build produces `artifacts/packages/CatHerder.Agents.AI.Gemini.0.1.0-preview.2.nupkg`.
The tracked preview.1 file in packages/ is historical, not the current build.

See [CHANGELOG.md](CHANGELOG.md) and [release checklist](docs/release.md).
Version 0.1.0-preview.2 is a release candidate for review, not a published package.

## Current Limitations

The following limits apply to the Interactions client unless stated otherwise.

- Google AI Studio API-key authentication only.
- Audio is input-only; model audio output is not mapped.
- Vertex AI auth is not implemented in Interactions. The supplemental SDK chat adapter can wrap a caller-configured Vertex client; live Vertex compatibility is unverified.
- Public low-level request/response DTOs are intentionally internal.
- Interaction lifecycle and stored background model recovery use the separate
  lifecycle client. Cancelling a local request does not guarantee server cancellation.
- File search, MCP and Computer Use tools and remote agents
  are not supported. The supported hosted-tool set is Google Search, code execution,
  URL context and Google Maps.
- Audio/video model output is unsupported. Inline image generation settings are opt-in;
  live compatibility remains unverified.
- Arbitrary provider-specific ChatOptions extensions and raw
  representation customization are not forwarded by this raw HTTP client.
- The client uses the May 2026 steps schema. Unknown output is an explicit protocol
  error; unknown lifecycle-only events without output are tolerated with a warning.
  Check live compatibility when the provider changes its API.
