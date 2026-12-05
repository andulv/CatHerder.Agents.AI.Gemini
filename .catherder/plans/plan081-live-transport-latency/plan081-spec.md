---
type: plan-spec
description: "Plan 081 - live, controlled latency comparison of Interactions vs GenerateContent under identical agent conditions; close the gap if it is ours"
status: ready
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-04T18:10:00+01:00
---
# Plan 081 Spec — Live transport latency: Interactions vs GenerateContent

## 0. Required Context

- `plan-task-standards`, `gemini-api-dev`, `gemini-interactions-api`, `nuget-manager`
- `AGENTS.md`, `.agents/project.instructions.md`, `.agents/catherder.project.instructions.md`,
  `project-status-roadmap.md`, [next-phase index](../next-phase-roadmap.md)
- [Plan 074](../plan074-streaming-progress-latency-benchmarks/plan074-spec.md) and its
  [latency evidence](../plan074-streaming-progress-latency-benchmarks/data/latency-evidence.md):
  the synthetic transport benchmark and the "no live benchmark was run" caveat this plan closes.
- [Plan 070](../plan070-official-google-genai-adapters/plan070-spec.md): the official adapters
  are supplemental; Interactions stays the default until parity is proven.
- [Plan 073](../plan073-meai-alignment-provider-options/plan073-spec.md) for option mapping
  (`MapChatOptionsToGenerationConfig`, `MapThinkingLevel`).
- This plan's [evidence](data/live-latency-evidence.md): the parent's live measurements that
  motivated it. Read it first; its numbers are the baseline.

## 1. Goal

Know, from live measurements under identical conditions, whether GenerateContent is faster than
Interactions per request, why, and whether any of the difference is ours to remove. If it is, remove
it. If it is not, record it so the parent (CatHerder) can choose a transport on evidence.

## 2. Context / Why

Plan 074 compared the two transports against a synthetic server and found our client adds about
70 ms per request (126 ms vs 54 ms on a text turn). That is the client's own overhead, measured
without a model. The parent's plan 250 then ran 192 live runs through both transports in the same
MAF agent loop (CodeMode's benchmark, Gemini 4 Neon, 8 tool scenarios, 4 modes, 2 repetitions) and
saw a much larger difference: median 4.4 s per model request on GenerateContent against 7.2 s on
Interactions, same prompt, same output-token counts. Paired by scenario, mode and repetition,
GenerateContent was faster in 42 of 48 runs (median −7 s).

Two things keep that from being a conclusion:

1. **The request shapes differ.** Captured on the wire for a trivial prompt, GenerateContent sends
   `{"contents":[…],"generationConfig":{}}` and our client sends
   `{"model":…,"input":…,"generation_config":{"thinking_summaries":"auto"}}`. Our client always
   adds `thinking_summaries`, and sends a `thinking_level` only when the caller set one.
2. **Variance is huge on both.** One trivial prompt ("Reply with OK", 41 input, 2 output, ~60
   reasoning tokens), five runs each: GenerateContent 2.9–25.0 s, Interactions 5.3–35.7 s. A single
   request lands anywhere in a 10× range, so a 48-pair comparison can mistake a run of lucky
   requests for a transport property.

The question the owner asked, "is GenerateContent always quicker?", therefore has no answer yet,
and the one setting our client adds by default has never been tested for cost.

## 3. What We Want To Achieve (Outcomes)

- A live, alternating, same-conditions comparison with enough samples to separate a per-request
  cost from variance, reported as distributions (median, p10/p90, n), not single medians.
- A measured answer to whether `thinking_summaries: "auto"` and the default thinking level cost
  latency on Interactions, and whether the two APIs run the model with the same thinking by default
  (reasoning-token counts on the same prompt are the check).
- One of three recorded outcomes: (a) the gap is our request shape, and it is removed or made
  opt-in; (b) the gap is the API, recorded with numbers, transport left as is; (c) the gap is
  variance within a bounded band, recorded as such. No "probably faster".
- The latency table added to plan 074's evidence file, marked live, with the exact commands.

## 4. Key Principles / Constraints

- Interactions stays the default client (plan 070). This plan changes a default only if the
  measurement shows the setting costs latency without changing answers; otherwise it documents.
- Same conditions means: same model, same prompt set, same tool declarations, same thinking level
  on both sides (set explicitly, never "one default each"), same non-streaming `GetResponseAsync`
  call the MAF agent loop makes, same region/endpoint, interleaved in time (A, B, A, B) so a slow
  minute hits both.
- Report distributions and paired differences; state n; show reasoning-token counts per sample so
  a speed difference is never a thinking difference in disguise.
- Live calls cost money and are credential-gated and bounded: a fixed budget per task, the exact
  command recorded, raw JSONL kept under ignored `artifacts/` with a sanitized summary committed.
  No credentials in the repository.
- Scope is this repository. The parent's provider selection (which transport CatHerder uses) is a
  separate parent decision; this plan supplies its evidence.
- No new public options for the sake of it. A setting becomes configurable only if T02 shows it
  changes latency and a host needs to choose.

## 5. Out of Scope

- Streaming latency and first-token progress (plan 074's streaming tasks cover it; this plan is
  the non-streaming agent loop the parent's benchmark uses).
- Context caching and service tiers (plan 078).
- Switching the parent to GenerateContent, or any parent code.
- Vertex AI endpoints.

## 6. Implementation Notes

Direction only.

- Extend `benchmarks/GeminiLatencyBenchmarks` (plan 074) with a live mode that alternates the two
  real adapters and records, per sample: adapter, prompt id, wall time, input/output/reasoning
  tokens, request id, HTTP status, and the thinking settings actually sent. It already has the
  alternating order and JSONL output; add the real clients behind the existing opt-in.
- Three prompt classes: a trivial reply (no thinking needed), a short tool-call turn (one function
  call), and a multi-tool reasoning turn from the CodeMode scenario set. At least 20 samples per
  adapter per class (about 120 live requests per run, pennies on Flash; use Gemini 4 Neon or 3.8
  Flash as the parent did, and one more model if budget allows).
- For the thinking question: run Interactions with `thinking_summaries` absent vs `"auto"` at the
  same explicit `thinking_level`, and GenerateContent at the same level, on the trivial class.
  Compare wall time and reasoning tokens.
- Statistics: median and p10/p90 per adapter, the paired difference per interleaved pair, and a
  bootstrap or sign test on the pairs. Write the method down before running so the result is not
  interpreted after the fact.

## 7. Open Questions

1. Is the gap ours? (resolved as a method: T01 measures it under equal thinking settings with
   interleaved samples and paired differences; T02 acts only on T01's recorded outcome, with the
   owner's disposition. No default changes before that.)
2. Do both APIs think the same by default? (resolved as a method: every sample records input,
   output and reasoning tokens, and T01 runs both adapters at one explicitly equal
   `thinking_level`; the reasoning-token medians decide, not the wall times.)
3. Should the default transport change? (resolved: not in this plan. The parent decides on this
   plan's evidence; plan 070's rule stands.)
4. Budget? (resolved by the owner at dispatch: one bounded run per task, exact cost recorded.)

## A. Revisions

2026-12-04 — Owner extended the comparison to six paths: raw HTTP, direct
IChatClient with a manual tool loop, and ChatClientAgent with MAF-managed tools,
for both APIs. Execute the same text, single-tool, and two-tool scenarios.
Use the non-streaming matrix mode in the existing benchmark. Record each HTTP
request and whole task, actual thinking settings, reasoning tokens, output and
tool correctness. Rotate order by block; fresh sessions and shared connection
pool. Compare only correct, matched-setting runs with equal request counts for
paired latency. Report unmatched settings and failures separately. The original
20 repetitions apply per matrix cell; minimum 600 HTTP calls for all scenarios,
possibly more for sequential tool turns (maximum 1080 at four calls per tool
scenario). The live caller must provide a hard HTTP request budget. Raw-only
summary omission is a separate experiment, not a claim about adapter defaults.
Add a stateless control: run the same six paths with Interactions `store:false`
(full-history replay) against stateless GenerateContent. The default stateful
matrix and stateless matrix remain separate. Capture `store` in every request and
compare only matched storage settings. No production defaults change in T01.
