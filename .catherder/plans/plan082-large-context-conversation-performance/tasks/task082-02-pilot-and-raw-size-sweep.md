---
type: task
description: "Task 082-02 - Run bounded raw HTTP size sweep and cache controls"
status: not-started
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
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

## Executor Verification

## Reviewer Verification

## Review Notes
