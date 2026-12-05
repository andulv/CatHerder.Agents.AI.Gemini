---
type: task
description: "Task 081-01 - Live alternating Interactions vs GenerateContent latency comparison; thinking-cost measurement"
status: implemented
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-05T04:20:00+01:00
---
## Required Context

Read `../plan081-spec.md`, `../plan081-implementation.md`, `../data/live-latency-evidence.md`,
plan 074's spec and its `benchmarks/GeminiLatencyBenchmarks`, and project instructions. Live calls
need the owner's go-ahead and a budget; confirm both before the first request.

## Objective

Replace the parent's 48-pair observation with a controlled, interleaved, same-thinking-level
comparison whose distributions can answer "is GenerateContent quicker, and why".

## Scope

Included: a live mode in the latency benchmark that alternates the two real adapters on three
prompt classes (trivial, one tool call, multi-tool reasoning) with at least 20 samples per adapter
and class; explicit identical `thinking_level` on both sides; per-sample wall time, input, output
and reasoning tokens, HTTP status, request id and the thinking settings actually sent; a second
Interactions pass with `thinking_summaries` absent at the same level; JSONL samples under ignored
`artifacts/`, a committed sanitized summary with median, p10/p90, paired differences and a sign
test on the pairs. The statistics method is written down before the run.

Excluded: streaming (plan 074), changing any default (T02), parent code.

The owner extended scope to six paths in spec revision A. Compare all six paths with
identical workloads. Run both provider-default Interactions storage and explicit
`store:false` (full-history replay); keep those matrices separate. Use raw-only runs for
summary omission. Run offline before using credentials; report wire mismatches rather than
silently modifying a request.

## Steps

1. Extend the benchmark's live mode; add the request-shape capture so the sent settings are
   recorded, not assumed.
2. Dry-run one sample per adapter with a fake key to confirm the harness, then run the live matrix
   within the agreed budget.
3. Compute the summary; record commands, commit, cost and the raw-sample location.

## Verification

- `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`,
  `bash scripts/verify-package.sh` pass with no new warnings.
- The committed summary states n per cell, shows both adapters' distributions and the paired
  sign test, and lists the reasoning-token medians per adapter and class.
- The Interactions request captured in the run shows exactly which thinking fields were sent.

---

Everything above this line is the task specification. Everything below is the
execution record.

# Execution

## Executor Notes
By: pi (claude-sonnet-4.6) @ 2026-12-05T04:20:00+01:00

- Executed the updated six-path plan on branch `plan081-six-path-benchmark`: raw HTTP,
  direct `IChatClient`, and `ChatClientAgent` for both Interactions and GenerateContent.
  Three synthetic workloads (text, one tool, two tools) ran non-streaming with explicit low
  thinking, equal output cap, exact tool/result validation and a shared HTTP pool.
- Added the missing storage control to the branch harness: `--store default|false` and per-
  request capture. `store:false` is lossless replay: raw, chat and MAF paths send every model
  step/signature plus results and never use `previous_interaction_id`.
- Default-state matrix (n=20/cell, 360 samples / 600 HTTP): raw Interactions slower by +1.61 s
  text, +2.96 s one-tool and +4.01 s multi; the same direction exists at chat/agent layers.
- Stateless matrix (`store:false`, n=20/cell, 360 samples / 600 HTTP): raw paired differences
  collapsed to -0.105 s, +0.362 s and -0.117 s respectively; chat/agent differences likewise
  center around zero with split wins and non-significant sign tests.
- Summary-omit raw control (`store:false`, 40 samples / 40 HTTP): Interactions 2.348 s vs
  GenerateContent 2.370 s, I-G +0.106 s, 11/9, p=0.824. This is a separate time window, so it
  is not used as a paired summary-cost claim.
- Measured host residual (whole task minus fully-buffered HTTP) was 0.2–0.9 ms median across
  the 18 six-path cells. Adapter/MAF timing is not the source of the seconds-scale gap.
- One harness repair was needed before live stateless data: raw `store:false` initially replayed
  only function calls, dropping earlier thought signatures, and the API correctly returned 400.
  The fix replays every original step and results; affected pilot samples were excluded. The
  full stateless matrix is 360/360 correct and wire-matched.
- Full sanitized report: `data/six-path-live-comparison-2026-12-05.md`. Raw JSONL is ignored
  in `artifacts/`; exact key/body data is not committed.

## Executor Verification
By: pi (claude-sonnet-4.6) @ 2026-12-05T04:20:00+01:00

- Offline six-path matrices: 36/36 correct for each of `--store default` and `--store false`
  (2 repeats; 60 requests each).
- Live pilot: 36/36 correct and wire-matched, 60 requests.
- Live default matrix: 360/360 correct and wire-matched, 600 requests (`plan081-sixpath-live.jsonl`).
- Live stateless matrix: 360/360 correct and wire-matched, 600 requests
  (`plan081-sixpath-storefalse-live.jsonl`).
- Live stateless raw summary-omit text control: 40/40, 40 requests
  (`plan081-sixpath-storefalse-summary-omit.jsonl`).
- Accepted-run cost basis: 1,240 API requests; 154,533 input, 13,157 output and 41,653 reasoning
  tokens. Provider responses do not expose billed USD; account usage is required for the exact
  monetary charge. Pilot/fixture-repair requests are excluded from this accepted-run basis.
- `dotnet build -c Release` — 0 warnings/errors.
- `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release` — 257/257 passed.
- `bash scripts/verify-package.sh` — independent package install passed.


## Reviewer Verification

## Review Notes
