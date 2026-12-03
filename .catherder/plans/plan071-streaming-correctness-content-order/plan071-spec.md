---
type: plan-spec
description: "Plan 071 - Streaming correctness and content ordering"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 071 Spec — Streaming correctness and content ordering

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: Critical. Dependencies: None. Establish this as the first implementation baseline.

## 1. Goal

Preserve model output and emit executable function calls only when their arguments are complete.

## 2. Context / Why

Source review of GeminiSseEventReducer.cs and GeminiInteractionsChatClient.cs found whitespace-rejecting text parsing, possible early local-call emission, text-first non-streaming mapping, synthetic truncation text and multiple enumeration of request messages. These are unverified defect candidates until reproduced.

## 3. What We Want To Achieve (Outcomes)

- Lossless ordered text, reasoning, media and tool records in both response paths.
- One complete local function call per provider call ID; no premature execution.
- Consistent finish reasons and protocol failure behavior without changing model text.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Preserve streaming delivery of text. Do not solve early tool execution by invoking tools in the provider. Preserve current name-map retention guarantees and explicit error policy.

## 5. Out of Scope

Stateless replay (072), public progress API (074), and wholesale parser rewrite (078).

## 6. Implementation Notes

Use synthetic SSE sequences and matching non-streaming fixtures. Verify actual step.start/delta/stop semantics against the pinned revision. Preserve raw content order, including interleaved text and calls on assistant input.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
