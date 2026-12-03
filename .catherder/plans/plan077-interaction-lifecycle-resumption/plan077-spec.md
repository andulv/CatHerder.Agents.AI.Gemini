---
type: plan-spec
description: "Plan 077 - Interaction lifecycle, cancellation and resumption"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 077 Spec — Interaction lifecycle, cancellation and resumption

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 072 state policy, 073 option/error contract and 071 reducer.

## 1. Goal

Expose provider interaction lifecycle separately from the synchronous chat contract and support verified recovery of background work.

## 2. Context / Why

Current cancellation stops the local HTTP request but does not guarantee server cancellation. Retrieval, deletion, background execution and stream reconnection are absent.

## 3. What We Want To Achieve (Outcomes)

- Small separate lifecycle interface for supported get/cancel/delete operations.
- Explicit background execution and polling/resumption where supported by the pinned API.
- Safe recovery without duplicate inference or local tool invocation.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

No hidden background jobs, automatic resubmission or destructive cleanup. Require caller-selected interaction ID and authorization; no cross-user access or logging sensitive IDs by default. Server cancellation/deletion must be explicit. Do not claim resumability for ordinary streams if provider only supports background interactions.

## 5. Out of Scope

Google managed agents, remote orchestration, parent job persistence/scheduler implementation.

## 6. Implementation Notes

Verify exact endpoints, terminal status, resume cursor and duplicate-event semantics. Use separate typed lifecycle result rather than forcing polling into IChatClient. Distinguish cancellation of waiting from explicit server cancellation.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
