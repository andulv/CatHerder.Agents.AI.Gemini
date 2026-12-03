---
type: plan-spec
description: "Plan 073 - MEAI alignment, middleware and provider options"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 073 Spec — MEAI alignment, middleware and provider options

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 071 baseline; coordinate public state policy with 072. T01/T02 may start before 072 implementation.

## 1. Goal

Make the provider a portable IChatClient with narrow provider-specific extensions and standard host integration.

## 2. Context / Why

The client reads AIAgent.CurrentRunContext.Session.StateBag directly, exposes an empty client-options class, and has different streaming/non-streaming HTTP exception shapes. Direct MEAI function-invocation loops may lack the ambient name map.

## 3. What We Want To Achieve (Outcomes)

- Portable function-result correlation and explicit compatibility path for MAF.
- Typed defaults and per-request overrides with documented precedence; controlled raw customization.
- DI/HttpClientFactory integration, service metadata, consistent exception classification and standard telemetry hooks.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

No global call-ID cache or cross-session state; preserve old persisted names and existing static factory entry points. Avoid duplicate MEAI middleware. No blanket automatic retries of inference requests. Do not expose API keys, prompt bodies, protected data or raw provider errors in default logs.

## 5. Out of Scope

Parent CatHerder DI migration; performance instrumentation beyond the shared telemetry contract (074); actual priority tier options (078).

## 6. Implementation Notes

Inspect pinned MEAI APIs and official Google/other providers before choosing a middleware seam. If removal of the MAF dependency cannot preserve stateful direct-tool loops, retain a narrow optional MAF bridge and document why. Keep raw override scope validated and do not expose arbitrary transport/auth mutations.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
