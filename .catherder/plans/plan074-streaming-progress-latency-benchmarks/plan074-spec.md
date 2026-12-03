---
type: plan-spec
description: "Plan 074 - Streaming progress and latency benchmarks"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 074 Spec — Streaming progress and latency benchmarks

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 071 for reliable events; baseline measurements can start immediately. Coordinate 073 telemetry.

## 1. Goal

Measure model communication latency and expose useful progress without mistaking incomplete tool calls for executable calls.

## 2. Context / Why

ResponseHeadersRead already delivers incremental SSE updates. The user can still wait through provider reasoning, hosted tools and inter-request gaps. There is no comparable latency benchmark or explicit progress contract.

## 3. What We Want To Achieve (Outcomes)

- Measured latency breakdown for Interactions and official GenerateContent.
- Optional structured progress for accepted requests, reasoning, hosted tool activity and complete local calls.
- Evidence-based recommendations for host-side early invocation and rendering.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Use standard MEAI content/diagnostics where supported. Do not inject synthetic progress into answer text or persisted model history; never expose partial tool arguments to untrusted viewers. No invocation in provider. Early execution remains a host decision with authorization and side-effect safeguards.

## 5. Out of Scope

Parent UI and orchestrator implementation, paid unrestricted benchmark runs, optimizing the parser before measurement (078).

## 6. Implementation Notes

Use monotonic timestamps and distinguish first headers, first event, first reasoning, first answer text, complete call, tool loop and terminal response. Mark unavailable metrics for the official SDK instead of inventing values. Compare successful runs separately from failures.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
