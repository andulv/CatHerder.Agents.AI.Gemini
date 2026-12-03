---
type: plan-spec
description: "Plan 078 - Context caching, service tiers and transport optimization"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 078 Spec — Context caching, service tiers and transport optimization

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: Medium. Dependencies: 074 baseline and 073 options/transport contract; coordinate 072 state policy and 076 file references.

## 1. Goal

Reduce actual latency, transmitted bytes and allocations based on measurements rather than speculative optimization.

## 2. Context / Why

Current raw HTTP path serializes to a string then UTF-8, buffers non-streaming JSON, clones SSE payloads and retains completed step state. Connection reuse, cache stability and service tier may have larger effects.

## 3. What We Want To Achieve (Outcomes)

- Verified opt-in service tier and caching controls where supported.
- Stable request layout guidance and cache-effectiveness metrics.
- Measured transport/serialization improvements without correctness regressions.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

No priority billing by default; no automatic paid upgrades. Preserve caller tool ordering and semantics unless proven safe; do not share cache state across tenants. Do not change API transport default or remove diagnostic information needed for replay. Keep only measured improvements.

## 5. Out of Scope

Rewriting the full provider, host prompt-cache policy, new inference models, automatic provider failover.

## 6. Implementation Notes

Verify implicit versus explicit cache capabilities per API/model and service-tier wire field. Compare HTTP/1.1 and HTTP/2 where negotiated; reuse HttpClientFactory. Use a realistic payload benchmark before optimizing JsonNode or switching parsers.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
