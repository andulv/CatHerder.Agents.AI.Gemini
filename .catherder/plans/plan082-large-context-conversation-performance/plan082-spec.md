---
type: plan-spec
description: "Plan 082 - large-context conversation latency, bandwidth, correctness and cost"
status: ready
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
---
# Plan 082 Spec — Large-context conversation performance

## 0. Required Context

- Read AGENTS.md, project instructions, the plan-task-standards skill and the benchmark README.
- [Plan 081](../plan081-live-transport-latency/plan081-spec.md) and [live evidence](../plan081-live-transport-latency/data/six-path-live-comparison-2026-12-05.md).
- [Plan 072](../plan072-stateful-stateless-replay/plan072-spec.md) for replay contracts, [Plan 074](../plan074-streaming-progress-latency-benchmarks/plan074-spec.md) for streaming measurement, [Plan 078](../plan078-caching-service-tier-transport/plan078-spec.md) for cache/tier evidence.
- Verify current provider contracts at execution: [model metadata](https://ai.google.dev/api/models), [token counting](https://ai.google.dev/gemini-api/docs/tokens), [context caching](https://ai.google.dev/gemini-api/docs/caching), [pricing](https://ai.google.dev/gemini-api/docs/pricing). Capture date, model and API revision. Do not assume the maximum context or a pricing threshold from a different model.

## 1. Goal

Determine where stateful Interactions, stateless Interactions and GenerateContent differ in latency, network traffic, cache effectiveness and cost as conversations grow, and whether there is a practical crossover. Establish evidence for the host's state policy without changing the package defaults.

## 2. Context / Why

Plan 081 tested short, non-streaming tasks on gemini-4-neon. Default Interactions storage was slower by seconds at raw HTTP. With store:false the paired API differences were inconclusive. Local host residuals were sub-millisecond in those fixtures. Large histories could change that result: stateful continuations send a reference and new input, while stateless paths replay complete history. The provider can still process and bill earlier context in a stateful turn; smaller transmitted payloads do not prove lower inference cost. Implicit cache behavior and context limits can differ by model, mode and timing.

## 3. What We Want To Achieve (Outcomes)

- Measurements at 1k, 10k, 50k, 100k, 200k, 500k, 750k and 900k input tokens, plus the largest safe distinct context supported by the selected model and both APIs. Report unsupported targets explicitly, not as fast samples. Add points around a measured crossover or a verified pricing tier boundary only if useful.
- A comparison of initial context submission, continuation latency and whole conversation amortized latency/cost. Measure the first continuation separately from later stable-prefix reuse.
- Correctness checks that prove the model can retrieve information from early, middle and recent turns at each size, including over 500k. Test a tool round trip and a growing history, not just a single large prompt.
- Measurements at raw HTTP for all primary cells; direct IChatClient and MAF ChatClientAgent checks at selected points to detect context-dependent host overhead and replay defects.
- A model-specific recommendation: stateful, stateless, no reliable crossover, or an unsupported mode/size. State confidence, applicable workload, cache conditions, required retention and session constraints.

## 4. Key Principles / Constraints

- Three primary arms: Interactions store omitted (verify server-managed state; previous_interaction_id), Interactions store:false (lossless full-history replay, no previous_interaction_id), GenerateContent full-history replay. No explicit cache resource or forced service tier; record actual tier and cache metrics. Do not mix different models in one comparison.
- Start with the same gemini-4-neon if available on both endpoints and if it supports the target size. Query model metadata and check documented/observed endpoint-specific context, request-byte and per-turn limits. If needed use a second mutually supported long-context model as a separate series. Do not claim Neon supports a particular maximum without evidence.
- Target sizes refer to total logical model input at a measured continuation, including instructions, tools, prior user/model/tool content, and known protocol overhead, not just newly sent tokens or bytes. Record target, measured/estimated logical context, provider input and cached counts separately. Reserve max_output_tokens and a conservative additional safety margin; respect model input/output limits and combined limits where applicable. Plan to add a boundary point at min(floor(0.95 * verified usable input limit), usable input limit minus required headroom), if distinct from existing targets. Never exceed a verified limit intentionally.
- Use deterministic synthetic text only. No production histories or secrets. Build varied, realistic code/document-like text and small conversation turns with distinct facts. Do not use a single repeated character as token filler. Generate corpus with a versioned seed and measure with countTokens for GenerateContent where supported. Interactions logical count may require an estimate calibrated against actual usage; record provenance and uncertainty instead of calling that estimate exact.
- Match model ID, explicit low thinking, summary policy (explicit none/false or documented equivalent on both), output cap (default 512), identical semantic prompts/tool declarations, authentication project, region, endpoint family, and hardware/network. Record actual settings from each request; fail or segregate mismatches. Preserve actual model steps/signatures; never synthesize or edit opaque signatures. Record if the actual logical histories diverge; do not assert byte-identical or token-identical contexts across APIs.
- Each independent block creates fresh conversations for the three arms. Rotate arm order and corpus-seed assignment; execute continuations in comparable time windows. Use a distinct seeded prefix per arm/block (same structure, different harmless nonce near the start) to reduce cross-arm implicit-cache reuse. Within a chain keep the prefix byte-stable where possible and append only new turns. Record actual cache hits; do not claim cold cache is guaranteed.
- Separate setup from measured follow-ups. Use equivalent initial input across arms, then at least one setup turn and three short continuations per chain, with exact-answer probes at different history positions. If endpoint limits require chunked setup, use the same turn schedule for all three arms; account for every request and cumulative context cost. Report inability to replay a large context as a capability result. Do not silently truncate, summarize, change model, or change storage mode.
- Preserve Plan 081's non-streaming comparison as the primary mode. Streaming is a small, separate follow-up subset for perceived latency (first visible text, not first thought). No mixture of streaming and non-streaming samples.
- Measure per HTTP request: status, retry/attempt count, model/version, response ID (sanitize if necessary), request body bytes, response body bytes, transmitted headers/encoding if measured, time to headers, full response time, provider usage fields (input, cached, output, reasoning, total), finish status, and storage mode. Body size is not actual TCP traffic; label accordingly. Measure whole task/chain latency, allocations and peak memory if practical (label scope), host residual, tool executions and correctness. Measure setup costs and cleanup separately; include them in end-to-end cost.
- Record full usage including hidden history when reported, and document anomalies: a provider count smaller than logical context is not evidence that unseen history is free. Do not double count reasoning if the provider's billed output definition includes it. Derive estimated cost from current model-specific price tiers and cached/uncached rates using verified usage semantics. Separate estimate from account billing. Include storage, cache resource and cleanup fees only if actually applicable. Compare actual billing for isolated project/run where available.
- Explicit budgets: no live inference without credentials and owner-approved USD ceiling, hard request cap, token-exposure cap, per-request timeout, and cleanup policy. Estimate conservative uncached costs at each checkpoint before sending, including all setup and tool-loop calls and pricing tiers; use verified upper bounds or stop when cannot bound the next request. No auto retry; count failed attempts and billable token-count calls. A canceled/timed-out request may still be billed. Stop when any cap would be exceeded. Store synthetic state only; delete created Interactions resources when supported and authorized after the chain, record cleanup failures and retention.
- Default CI remains offline; raw JSONL in ignored artifacts; commit sanitized aggregates, commands, fixture hash and evidence. Do not print full request bodies, credentials, tool signatures, or private histories. Plan 081 regression tests must remain green.

## 5. Out of Scope

- Changing provider or parent default transport/state policy; new production caching abstraction; automated fallback; Vertex; multimodal/hosted tool comparisons; broad multi-model or concurrency sweeps.
- A full 7-path × all sizes × all scenarios × streaming matrix by default. Raw arms locate the interesting points; adapter/agent and streaming subsets confirm only where valuable.
- Claiming a general performance crossover when there are insufficient paired observations or when the endpoints have different capabilities.

## 6. Implementation Notes

Extend benchmarks/GeminiLatencyBenchmarks using a separate long-context mode, leaving --matrix behavior intact. Reuse Plan 081's transport timing, wire capture, exact checks and paired statistics. The implementation tasks define fixture generation, pilot, staged runs and analysis. Keep all new dependencies optional or avoid them. Use a small 1k offline fixture and mock budget/limit handling in CI, not massive live inputs.

Primary run: three arms, three independent blocks per supported target, one initial setup submission plus three continuations per chain when single-request setup is possible. At eight fixed sizes this is 288 inference requests and approximately 90.4M logical input tokens (before the extra boundary, tool turns, count calls, setup expansion, output or overhead). This is an exposure estimate, not a monetary quote or an authorized budget. Select a smaller pilot before expanding. Increase to 10–20 blocks only at ambiguous/crossover points under a new cap. Report n, individual failures, medians, p10/p90 and paired differences; use exact sign test or paired bootstrap with stated method when sample size allows. Small n is screening evidence only.

## 7. Open Questions

1. Which model and maximum? (resolved as a gate: start with Plan 081 model, verify actual common limits, use a separate supported long-context model if necessary; mark unsupported points.)
2. Which state modes? (resolved: three primary arms, raw first, selected chat and agent follow-ups.)
3. What constitutes a cold cache? (resolved: independent distinct prefixes and observed usage; no guarantee of cold state.)
4. How much live budget? (resolved as an execution gate: no paid inference until the owner approves a USD ceiling and request/token caps for the staged estimate; stop if the next request cannot be bounded.)
5. Should defaults change? (resolved: this plan reports evidence only; a separate decision authorizes any code/default change.)
