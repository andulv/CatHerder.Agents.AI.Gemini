# Supplemental Google.GenAI adapter contract

Package target: Google.GenAI 2.2.0; verify the actual NuGet package in CI. Source research:
[official adapter extensions](https://github.com/googleapis/dotnet-genai/blob/main/Google.GenAI/GoogleGenAIExtensions.cs),
[chat adapter](https://github.com/googleapis/dotnet-genai/blob/main/Google.GenAI/GoogleGenAIChatClient.cs),
[file adapter](https://github.com/googleapis/dotnet-genai/blob/main/Google.GenAI/GoogleGenAIHostedFileClient.cs),
[SDK client](https://github.com/googleapis/dotnet-genai/blob/main/Google.GenAI/Client.cs).
Main source is newer than 2.2.0; package probes, not source alone, determine the contract.

| Capability | Interactions client | Official GenerateContent/Files adapters |
|---|---|---|
| Text and local functions | Supported, including streamed function calls | Official mapping, supported; provider schema differs |
| Hosted tools | Search, execution, URL context, Maps mapped to MEAI content | Official tool selection and content mapping; search/execution mapping present; exact parity for URL context/Maps not established |
| Reasoning | Summaries/protected signatures; explicit effort conventions | SDK mapping and provider model capabilities; not identical |
| Images, PDF, audio | Inline bytes/URI; function-result media adaptations | SDK message/media mapping; no claim of identical function-result behavior |
| Hosted files | Rejected in current Interactions input | Official Files API: upload, get, list, download, delete. Provider may restrict download by file type |
| Streaming | Steps SSE, explicit protocol/failure policy | SDK GenerateContent streaming; different events and errors |
| Provider state | previous_interaction_id and MAF session name map | Transcript-based GenerateContent; not a replacement for interaction IDs |
| Failure behavior | GeminiApiException / GeminiProtocolException | Official SDK exceptions and MEAI content; not guaranteed identical |
| AI Studio | API key | SDK API key |
| Vertex | Not supported | Caller may configure SDK for Vertex; hosted Files Developer API only; no live Vertex verification |
| Disposal | Client factory owns HTTP transport | Official adapters borrow the SDK Client; caller disposes it. Owned factories must dispose the SDK Client. |
| Raw options | Limited documented extensions | Official SDK RawRepresentationFactory behavior |

## Decision

Go for both supplemental APIs. Keep all Interactions APIs and defaults unchanged.
Expose explicitly named extensions for caller-owned SDK Client, Models and Files.
Provide API-key factories that own the SDK Client and release it on disposal.
Use the official AsIChatClient/AsIHostedFileClient adapters, with delegating ownership wrappers only.
Expose MEAI experimental hosted-file methods with the same diagnostic ID as MEAI, rather than hiding or suppressing the warning in the package.
Tests will use injected HttpClientFactory and scripted HTTP responses. The scratch probe and final package tests establish only offline compatibility, not live feature parity.

## Probe result

[CI 47168596114](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47168596114) passed the exact 2.2.0 package probe. Text response, model metadata, SDK identity, hosted-file metadata, and borrowed-client reuse were verified against a fake HTTP endpoint. Live parity remains unverified.


## Final verification and parent handoff

CI [47170542267](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267) on commit `71fe089`: restore and build passed (0 warnings, 0 errors), 149 offline unit tests passed, 11 credential-gated integration tests skipped. Preview.2 pack, contents/dependency inspection and isolated independent consumer restore/build/run passed. No live Gemini calls, parent repository changes or publication.

Interactions remains the default. The parent repository must verify its own central package graph, live provider behavior and migration of persisted hosted-function records. Standard `AsAIAgent` extension calls resolve to MAF; custom `clientFactory` extension calls must use `AsGeminiAIAgent` or the retained static compatibility overload. Collective review and publication approval are pending.
