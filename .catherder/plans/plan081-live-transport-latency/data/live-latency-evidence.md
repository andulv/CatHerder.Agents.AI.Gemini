---
type: reference
description: "Plan 081 - live measurements from the parent (catherder-dev plan 250) that motivate the controlled comparison"
snapshot_date: 2026-12-04
---
# Live latency evidence: Interactions vs GenerateContent (from the parent)

Source: catherder-dev plan 250, task 06, "compact description live check", Gemini runs on
2026-12-04. Harness: the CodeMode submodule's `MafProviderBenchmark` (plain MAF
`ChatClientAgent`, non-streaming `GetResponseAsync`, synthetic tools with exact-answer scoring).
Raw reports: catherder-dev `.catherder/plans/plan250-codemode-core-cli/data/codemode-compact-2026-12-04/`
(`neon-*.json` = Interactions, `neon-gen-*.json` = GenerateContent). Both adapters are the ones
this package ships: `GeminiInteractionsChatClient` and Google.GenAI 2.2.0's `AsIChatClient()`.

## 1. The benchmark: 48 interleaved-by-scenario pairs, Gemini 4 Neon

8 tool scenarios × modes OffConcurrent, On, Only × 2 repetitions, each run through both adapters
(sequential runs, about 45 minutes apart). Seconds per run (model requests plus tool calls;
process start excluded), paired by scenario, mode and repetition:

| | GenerateContent faster | Interactions faster |
|---|---:|---:|
| All 48 pairs | 42 | 6 |
| The 44 pairs with the same number of model requests | 40 | 4 |

Median paired difference −7.0 s (mean −7.6 s). Median seconds per model request: GenerateContent
4.4 s, Interactions 7.2 s. Correctness 16/16 in every mode on both adapters; output-token counts
are the same on paired runs. The 6 exceptions are single slow requests (one 51 s and one 61 s
GenerateContent call), not a pattern.

## 2. The request shapes differ

Captured on the wire for the prompt "Reply with the single word OK." (generateContent through a
local logging proxy; Interactions through a delegating handler):

- GenerateContent: `{"contents":[{"parts":[{"text":"Reply with the single word OK."}],"role":"user"}],"generationConfig":{}}`
- Interactions: `{"model":"gemini-4-neon","input":"Reply with the single word OK.","generation_config":{"thinking_summaries":"auto"}}`

`MapChatOptionsToGenerationConfig` always sets `ThinkingSummaries = "auto"`; `MapThinkingLevel`
adds `thinking_level` only when the caller set a reasoning effort. Neither side had one in the
benchmark. So the two APIs were **not** sent the same thinking configuration.

## 3. Variance dwarfs a single sample

Five runs each of the trivial prompt, same minute:

| | Input / output / reasoning tokens | Median | Min | Max |
|---|---|---:|---:|---:|
| GenerateContent | 41 / 2 / 61 | 7.0 s | 2.9 s | 25.0 s |
| Interactions | 41 / 2 / 58 | 12.7 s | 5.3 s | 35.7 s |

Same token counts (so the model did the same work), a 3 s to 36 s range on both. Gemini 4 Neon
spends about 60 reasoning tokens on a prompt that needs none, by default on both APIs.

## 4. What this does and does not show

- Shows: a consistent multi-second per-request gap in this run, with equal token counts; two
  request shapes that differ in thinking configuration; large variance on both sides.
- Does not show: whether the gap is the API, our `thinking_summaries` default, a different default
  thinking level per API, or a run of lucky requests. A 48-pair comparison at this variance cannot
  tell those apart, and the thinking configuration was not held equal.
- Plan 074's synthetic benchmark measured our client's own overhead at about 70 ms per request
  (126 vs 54 ms on a text turn), which cannot account for seconds.

## 5. Correction note

An earlier pairing table circulated in chat compared some Interactions files against themselves
(a glob that matched both `neon-*.json` and `neon-gen-*.json` under one key) and showed 24
"identical" pairs. The table in §1 is the corrected pairing from the per-scenario files. The
conclusion (mostly faster, with exceptions) did not change; the identical pairs were an artifact.
