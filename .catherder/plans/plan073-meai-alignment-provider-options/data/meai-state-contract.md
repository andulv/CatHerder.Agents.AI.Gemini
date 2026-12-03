# MEAI and Interactions contract

Baseline c63607e. Pinned SDKs: MAF 1.28.0; Google.GenAI 2.2.0; MEAI transitive package version to be checked in CI. MEAI source inspected at v10.11.1.

## Function calls

The [MEAI invocation loop](https://github.com/dotnet/extensions/blob/v10.11.1/src/Libraries/Microsoft.Extensions.AI/ChatCompletion/FunctionInvokingChatClient.cs) has protected virtual CreateResponseMessages. Its ordinary result factory does not stamp the function name. A server-state response has ConversationId, so the next inner-client request can carry only FunctionResultContent, without its matching call. The Gemini May 2026 API in practice requires function_result.name (previous live evidence in Plan 065). The existing MAF session map solves this within MAF only.

Use an optional GeminiFunctionInvokingChatClient subclass of the standard invocation middleware, not a second invocation engine. Stamp the authoritative call name on ordinary result contents, including tool errors. The host can also set durable name metadata on direct tool results. Retain the MAF state-bag bridge for existing MAF users; no process-wide cache and no change to existing name lookup precedence. Approval response paths have separate code in MEAI; do not claim portable stateful approval support until covered. Stateless mode instead replays the full transcript, including original call steps.

## Shared options and state policy

Use GeminiInteractionsChatClientOptions for immutable client defaults and a namespaced typed per-request override in ChatOptions.AdditionalProperties. Support JSON round trips of override values; reject invalid or unknown override fields. Standard ChatOptions remain authoritative. Preserve existing defaults. No general-purpose raw override until a separately verified contract protects authentication, model, state, and streaming invariants.

For Plan 072, model the policy as stateful (default, omit store unless explicit) or stateless (store:false, no previous_interaction_id, no ConversationId). Reject conflicting continuation IDs. Stateless input must contain all exact model steps, including protected thoughts and hosted activity. Google documents this at https://ai.google.dev/gemini-api/docs/get-started and https://ai.google.dev/gemini-api/docs/thought-signatures. RawRepresentation alone is not durable. Attach versioned JSON step metadata to the assistant message, preserve via AIJsonUtilities, and verify streaming aggregation preserves the metadata. Do not reconstruct opaque provider steps from display content. If stream protocol cannot supply exact required step fields, reject that mode until verified. Plan 072 owns implementation.

## Other alignment

Use standard injected HttpClient ownership and MEAI ChatClientBuilder/DI registration. No extra retry loop. Keep GeminiSseNegotiationException for negotiation failures, but derive from GeminiApiException for shared parsed metadata. Remove raw response bodies and unrecognized SSE line contents from default logs. Keep raw error bodies on exception objects for explicit authorized inspection. Use standard MEAI OpenTelemetry middleware; benchmark instrumentation belongs to Plan 074.

## Verification

Actual package API compatibility, ordinary stateful MEAI loops, persisted result metadata and concurrent isolated sessions must be verified by offline CI. Live API acceptance and parent integration remain review gates.
