# CatHerder.Agents.AI.Gemini

`CatHerder.Agents.AI.Gemini` provides a Microsoft Agent Framework / `Microsoft.Extensions.AI` `IChatClient` implementation for the Google Gemini Interactions API.

This package is preview-quality. It targets the Interactions API, not the older Gemini Generative API wrapper packages.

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

## Streaming

```csharp
await foreach (var update in client.GetStreamingResponseAsync([
    new ChatMessage(ChatRole.User, "Stream a short answer.")
]))
{
    Console.Write(update.Text);
}
```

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

Nothing is dropped silently: other media types (e.g. `video/*`), `HostedFileContent`, and
content a message role cannot carry throw `NotSupportedException` before any request is sent.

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

## Current Limitations

- Google AI Studio API-key authentication only.
- Audio is input-only; model audio output is not mapped.
- Vertex AI auth is not implemented yet.
- Public low-level request/response DTOs are intentionally internal.
- Streaming event handling is based on observed Interactions SSE shapes and may evolve with the API.
