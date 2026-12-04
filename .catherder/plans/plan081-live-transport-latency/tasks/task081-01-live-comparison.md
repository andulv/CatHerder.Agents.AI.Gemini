---
type: task
description: "Task 081-01 - Live alternating Interactions vs GenerateContent latency comparison; thinking-cost measurement"
status: in-progress
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-04T18:10:00+01:00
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
identical workloads. Use raw-only runs for summary omission. Run offline before
using credentials; report wire mismatches rather than silently modify a request.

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

## Executor Verification

## Reviewer Verification

## Review Notes
