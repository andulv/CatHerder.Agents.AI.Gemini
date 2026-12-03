---
type: task
description: "Map or reject response content"
status: implemented
created: 2026-12-03T18:31:00+01:00
updated: 2026-12-03T18:51:00+01:00
---
## Required Context

Read plan066-spec.md, plan066-implementation.md, the audit and issue #3.

## Objective

Map or reject response content.

## Scope

Reject unknown output blocks/events; explicitly skip input/result echoes, map non-streaming thoughts and reconcile hosted tool suffix policy; tests for streaming and non-streaming.

## Steps

1. Inspect the existing code and relevant API contract.
2. Implement the scoped behavior.
3. Add or update focused offline regression tests.

## Verification

Run standalone .NET 11 CI and record actual results. Do not call the live API without credentials.

---

# Execution

## Executor Notes



## Executor Verification

CI 47166891009: 125/125 unit tests, build zero warnings/errors, pack passed. Unknown suffixes reject; lifecycle events without output warn. No live calls. Independent review pending.

## Reviewer Verification

## Review Notes
