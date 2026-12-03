---
type: task
description: "Task 065-05 — verify retry and established stream lifecycle"
status: implemented
created: 2026-12-03T18:55:00+01:00
updated: 2026-12-03T18:56:47+01:00
---
## Required Context

Read the Plan 065 spec, previous tests, Plan 066 failure handling and issue #4.

## Objective

Verify result-name entries survive failed requests and are removed after successful retries.

## Scope

Offline regression tests through real MAF agent sessions. Confirm HTTP and malformed response retry, provider error after partial stream, incomplete stream, early disposal and cancellation. Verify the retried result still has a name. If a defect is found, make the minimal fix.

## Steps

1. Reproduce the HTTP failure followed by a retry using the same session.
2. Exercise stream lifecycle failure paths with a pending call.
3. Assert retained map entries and successful prune on retry.
4. Run the standalone build and offline unit tests.

## Verification

GitHub Actions restore/build/unit tests/pack pass. No new live API calls.

---

# Execution

## Executor Notes

Previous T03 did not actually perform the retry and only tested failed SSE negotiation. Plan 066 provides the explicit terminal/failure semantics this task depends on.

## Executor Verification

CI 47168070143: all six new MAF session tests passed; 138/138 unit tests, clean .NET 11 build and package creation. Actual retries prune the resolved name and retain unrelated entries. The earlier gated live API name requirement was verified in October; no new live calls. Collective review pending.

## Reviewer Verification

## Review Notes
