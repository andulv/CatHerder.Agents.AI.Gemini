---
type: plan-spec
description: "Plan 072 - Stateful and stateless execution with lossless replay"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 072 Spec — Stateful and stateless execution with lossless replay

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 071 first; coordinate option and metadata contracts with 073.

## 1. Goal

Give the host explicit control of server-managed or client-managed interaction history and preserve required Gemini replay data.

## 2. Context / Why

Current requests use previous_interaction_id and responses advertise ConversationId. Assistant replay omits hosted records and protected reasoning data. This limits branching, recovery and data-retention control. The exact stateless replay contract needs verification for the pinned API revision and supported model families.

## 3. What We Want To Achieve (Outcomes)

- Explicit stateful/stateless policy with backward-compatible stateful default.
- Durable lossless provider-step metadata through MEAI JSON serialization.
- Correct continuation, branching and tool loops without relying on an ambient MAF session in stateless mode.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Never advertise a server continuation ID in stateless mode. Do not silently switch modes after failure or replay side-effecting tools. Preserve encrypted signatures as opaque data; never log them. Treat provider-specific replay metadata as untrusted data and validate provenance, shape and model compatibility.

## 5. Out of Scope

Automatic recovery by executing previous local tools; provider lifecycle operations (077); CatHerder history migration implementation.

## 6. Implementation Notes

Verify store:false, previous_interaction_id compatibility, exact required replay steps and response identifiers. RawRepresentation alone is not durable. Prefer standard MEAI fields where sufficient and namespaced serializable metadata for lossless provider-only data.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
