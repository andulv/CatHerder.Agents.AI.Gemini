# Changelog

## 0.1.0-preview.2 — unpublished review candidate

### Added
- Opt-in stateless Interactions (`Store = false`), versioned lossless replay envelopes, strict streaming step reconstruction and transcript-based tool-result correlation (Plan 072).
- Portable MEAI function-invocation wrapper, durable result names, typed request defaults/overrides, explicit HTTP ownership and standard DI/telemetry integration (Plan 073).
- Official Google.GenAI 2.2.0 GenerateContent and experimental MEAI hosted-file adapters, with explicit SDK ownership.
- Standalone .NET 11 CI, clean-package install check and credential-gated integration test verification.
- Seed and tool-selection options, typed thought summaries and protected signatures.

### Fixed
- Preserve streaming whitespace and ordered response/replay content; finalize local calls only at completion, reject duplicate/conflicting IDs, and enumerate request messages once. Report truncation through finish reason rather than synthetic answer text (Plan 071).
- Persisted function-result names resolve from genuine CLR and JSON string metadata.
- Function-name map retry, cancellation and early-disposal behavior verified through real MAF sessions.
- Streaming hosted tools retain later argument deltas and emit completed step content.

### Breaking behavior
- Interactions no longer requests `thinking_summaries: "auto"` by default. An unset `IncludeThinkingSummaries` omits the field; set it to `true` for `"auto"` or `false` for `"none"`. Plan 081 found the seconds-scale transport gap at default Interactions storage (`store` omitted), not in the chat/MAF abstractions; stateless `store:false` brought the APIs into an overlapping variance band.
- GeminiSseNegotiationException derives from GeminiApiException; catch the more specific subtype first. Arbitrary raw request factories are explicitly rejected.
- Standard `AsAIAgent` extension calls now resolve to MAF. For a custom `clientFactory`, use `AsGeminiAIAgent`; the previous static overload signatures remain available.
- Built-in tools use dedicated or base MEAI hosted-tool content types. Previously persisted informational function records may need migration by the host.
- Provider failures and incomplete streams now throw. Unknown output types and unsupported options fail explicitly instead of silently disappearing.
- Unsupported frequency/presence penalties and a single-tool-only restriction throw before HTTP.

### Compatibility
- .NET 11; standalone Microsoft.Agents.AI 1.28.0 and Google.GenAI 2.2.0.
- Interactions remains the default. GenerateContent and Files are supplemental.
- New live provider acceptance and parent CatHerder integration remain pending review.

## 0.1.0-preview.1

Historical extraction package. The checked-in binary predates later source changes.
