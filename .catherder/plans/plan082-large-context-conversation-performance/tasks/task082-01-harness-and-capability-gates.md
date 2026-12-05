---
type: task
description: "Task 082-01 - Extend harness and verify limits, fixtures and budget gates"
status: not-started
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
---
## Required Context

Read ../plan082-spec.md, ../plan082-implementation.md, Plan 081's evidence and benchmark source, project instructions and plan-task-standards. Follow the approved live budget gates.

## Objective

Prepare a reproducible long-context harness that cannot send unbounded paid requests.

## Scope

Benchmark code, offline tests, corpus manifest, capability and cost preflight. No full live run.

## Steps

1. Add a long-context CLI mode to the existing benchmark. Keep the old matrix and streaming paths unchanged. Require explicit live flag, credentials, model, size(s), repetitions, hard request cap, logical token-exposure cap, USD cap and timeout. Default to offline dry-run.
2. Implement a deterministic corpus generator with versioned seed, varied text, early/middle/late facts and exact expected responses. Add token calibration, target tolerance (suggest ±5% before the verified limit, otherwise document), boundary headroom and request-size checks. Capture target and measured/estimated logical context separately.
3. Extend the three raw paths with comparable setup and follow-ups, retaining actual returned model steps and signatures on replay. Provide the direct chat and agent hooks using Plan 081's paths. Verify store and previous_interaction_id behavior, summaries, output cap, and reasoning on every wire request.
4. Add accounting for setup, each continuation, usage, byte sizes, host residual, process memory/allocations if practical, cleanup and failed/canceled attempts. Add strict budget reservation before dispatch and reject unknown/unbounded next-request cost.
5. Produce a preflight manifest with live model limits, estimated per-size input exposure, current price tiers, cost ranges, and requests. Fetch model metadata or use documented/observed limits as authorized; do not send live inference in the dry-run. Verify before the first paid pilot.
6. Add an offline fixture with synthetic large-size limit/overflow and budget-stop cases, exact tool-result checks, stateful incremental request versus stateless replay checks, and an offline CI smoke run. Do not include large live payloads in CI.

## Verification

- Build, all unit tests, existing Plan 081 matrix and package verification pass.
- Offline tests prove that invalid options, unknown bounds, exhausted budgets, unsupported context limits and cancellation do not dispatch extra inference requests.
- Wire fixtures prove lossless replay, retained signatures, correct incremental state and prefix stability.
- Dry-run lists every proposed size including 750k and 900k and explains any limit or unresolved capability; no credentials or full bodies appear in JSONL.

---

Everything above this line is the task specification. Everything below is the execution record.

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
