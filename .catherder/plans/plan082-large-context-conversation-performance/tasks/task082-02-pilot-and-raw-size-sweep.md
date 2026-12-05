---
type: task
description: "Task 082-02 - Run bounded raw HTTP size sweep and cache controls"
status: implemented
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T16:05:00+01:00
---
## Required Context

Read ../plan082-spec.md, ../plan082-implementation.md, Plan 081's evidence and benchmark source, project instructions and plan-task-standards. Follow the approved live budget gates.

## Objective

Measure the relationship between context size and actual latency before expanding the matrix.

## Scope

Non-streaming raw HTTP; three primary modes. Fresh chains, setup cost, short continuations and implicit cache observation. Paid only after budget approval.

## Steps

1. Record the owner-approved limits and exact commands before inference. Pilot at 1k and 50k with one independent block; inspect actual usage, early/middle/late retrieval, cache fields, state, wire settings and billing estimate. Stop on mismatches.
2. Run a one-block capability ladder through 100k, 200k, 500k, 750k, 900k and safe boundary, subject to verified limits. Include 10k in the full ladder. Stop a mode/size on unsupported or context-limit errors; do not substitute silent truncation. Count the pilot as a block only if it uses exactly the locked protocol and no tuning was based on its outcomes.
3. For each supported target, run up to three independent blocks. In each block rotate the three arms; build comparable new synthetic conversations, record all setup requests, then issue three short continuations with exact retrieval of early, middle and late facts. Use distinct prefixes across arms/blocks, stable prefix within each arm. Capture timestamps and cache-hit ratios; report first vs later continuation separately. Keep the logical context in the declared target band; record drift.
4. If single-request setup is not accepted, try the same bounded chunked multi-turn schedule on all arms only after recalculating cost and obtaining approval if needed. Record the actual limit and what was tried.
5. Compare same-block paired latency and per-chain amortized cost; report unsupported modes and error rates. Inspect whether warm cache and storage state interact. Keep raw JSONL local; commit aggregate evidence and commands.

## Verification

- Each approved reachable size has a result or a specific capability/budget blocker, including explicit results above 500k when supported.
- Per-block and per-turn correctness, request counts, logical context, provider usage, cache ratios, bytes, latency and estimated costs are present; setup and cleanup are not hidden.
- Repeated requests do not exceed any approved cap; no live path retries automatically.
- A committed preliminary report identifies candidates for confirmation, not a statistically proven crossover from three blocks.

---

Everything above this line is the task specification. Everything below is the execution record.

# Execution

## Executor Notes
By: pi (claude-sonnet-4.6) @ 2026-12-05T16:05:00+01:00

- Executed only the approved first two stages: 1k/50k pilot, then 200k/500k/900k raw ladder.
  No additional point or layer was added. Commands used hard $65 / 90 requests / 30M tokens /
  300s gates and no retry policy.
- 1k, 50k and 200k completed 3/3 arms with exact early/middle/late answers. 500k and 900k
  received real requests but one or more arms hit HTTP 429; the run stopped those cells and made
  no retry. These are quota/rate-limit blockers, not semantic or known context-limit rejections.
- 200k evidence: stateful initial 34.75 s and ~761k-byte initial request, then 274-byte
  continuations; stateless/GenerateContent ~3.04MB chain request bytes; all continuations ~99%
  cached. Stateful whole chain 49.75 s vs 26.81/19.63 s.
- Evidence committed in `data/t02-pilot-and-size-sweep.md`; raw ignored JSONL:
  `artifacts/benchmarks/plan082-pilot.jsonl`, `plan082-size-sweep.jsonl`.

## Executor Verification
By: pi (claude-sonnet-4.6) @ 2026-12-05T16:05:00+01:00

- T02 pilot: 6/6 correct, 27 HTTP calls, 517,143 reserved input tokens, $1.58142 estimate.
- Incremental 200/500/900 stage: 28 attempts, $24.753969 estimate. 200k 3/3 correct;
  500k/900k emitted specific 429 observations (500k stateless got 2 turns, 900k GenerateContent
  got 2, other first requests 429) and were not retried or called successful.
- Caps held: 90-request and 30M-token caps were not exceeded; $65 cap held. 1k/50k/200k
  correctness, bytes, provider usage, cache values and each failure status are in the report.
- Build/unit/package/Plan081 regression and validator remain green (recorded from T01; rerun
  after the report in this task's final gate).


## Reviewer Verification

## Review Notes
