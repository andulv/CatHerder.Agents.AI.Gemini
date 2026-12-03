---
type: plan-spec
description: "Plan 075 - Citations, annotations and complete usage metadata"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 075 Spec — Citations, annotations and complete usage metadata

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 071 ordered content; coordinate durable metadata with 072/073.

## 1. Goal

Preserve attribution and accounting information in portable MEAI content and provider metadata.

## 2. Context / Why

GeminiBuiltInToolBridge exposes URLs/titles and GeminiUsageMapper maps aggregate token counts, but generated-text attribution, per-modality usage and grounding counts are not mapped completely.

## 3. What We Want To Achieve (Outcomes)

- Correct MEAI citation/annotation mapping linked to generated text.
- Streaming/non-streaming attribution parity and durable grounding metadata.
- Accurate aggregate, cached, thought, tool-use and supported modality/grounding counts.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Do not invent source spans or URLs; retain exact provider text and documented offset units. Avoid double counting usage snapshots or caching tokens. Preserve unrecognized provider metadata without treating it as executable content.

## 5. Out of Scope

Host citation UI, provider-side file search implementation (080), billing rate calculations.

## 6. Implementation Notes

Verify exact annotation wire schema and pinned MEAI annotation types; use namespaced JSON metadata if no portable field exists. Test text offsets for Unicode and delayed annotations; distinguish provider total tokens from component totals.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
