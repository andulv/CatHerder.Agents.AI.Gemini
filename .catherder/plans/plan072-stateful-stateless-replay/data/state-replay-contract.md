# State and replay contract

Baseline Plan 071/073. References: [Google multi-turn guide](https://ai.google.dev/gemini-api/docs/get-started), [thought signatures](https://ai.google.dev/gemini-api/docs/thought-signatures), [SSE protocol](https://ai.google.dev/gemini-api/docs/streaming), [MEAI response aggregation](https://github.com/dotnet/extensions/blob/v10.11.1/src/Libraries/Microsoft.Extensions.AI.Abstractions/ChatCompletion/ChatResponseExtensions.cs).

| Policy | Request | Response | History |
|---|---|---|---|
| Default | omit store; previous_interaction_id if supplied | ResponseId and ConversationId | Existing stateful behavior |
| Explicit stored | store:true | ResponseId and ConversationId | Same |
| Stateless | store:false, never previous_interaction_id; input step array | ResponseId only | Caller preserves original input and every model-generated step |

In stateless mode require versioned JSON metadata on all assistant messages. Record API revision and requested model. Reject model mismatch, missing metadata and provider input echoes in the envelope. Store original model steps in order; input echoes (user_input/function_result) are already present in the caller history and must not be duplicated. Do not replay display summaries in place of opaque provider data. Local result names must resolve from earlier raw local function steps (not ambient MAF or caller-provided name). No automatic mode switch.

Non-streaming uses the exact model steps from the response JSON. Streaming terminal has no steps; assemble step.start, documented text/image/thought/argument/hosted deltas and step.stop. Preserve fields in initial and final snapshots; reject ambiguous conflicting fields rather than silently overwrite opaque data. Require a completed step and thought signature. Merge consecutive text chunks, preserving exact text. Unsupported delta fields or missing step boundaries fail explicitly in stateless mode. No claim of universal streaming parity, especially new annotations or modalities; extend with Plans 075/079.

MEAI aggregation scopes AdditionalProperties to ChatMessage when MessageId is present. Place envelope on terminal update, use a stable local message ID if provider ID absent, and verify AIJsonUtilities persistence and ordinary MEAI/MAF loops. This contract is not a security signature: the host must trust its stored history and authorize every tool call; validate shape and model/revision, never log opaque signatures. Do not put original raw steps into default stateful durable history.

Live acceptance remains gated. Use deterministic sanitized fixtures to prove local behavior and record unsupported combinations. Server-side storage and cancellation are separate lifecycle features.
