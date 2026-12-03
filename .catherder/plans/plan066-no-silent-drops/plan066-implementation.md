---
type: plan-implementation
description: "Implement explicit failure and content/option handling"
status: active
created: 2026-12-03T18:31:00+01:00
updated: 2026-12-03T18:52:31+01:00
---
# Plan 066 Implementation

## 0. Required Context

Read plan066-spec.md, audit and GitHub issue #3. Coordinate with Plan 065 (#4).

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P066-T01: Propagate provider failures and incomplete streams](tasks/task066-01-failure-propagation.md) |
| `implemented` | [Task P066-T02: Map or reject response content](tasks/task066-02-response-content.md) |
| `implemented` | [Task P066-T03: Map or reject ChatOptions](tasks/task066-03-chat-options.md) |
| `in-progress` | [Task P066-T04: Document limits and verify](tasks/task066-04-docs-validation.md) |

## 2. Task Parallelism

Execute in order. Failure semantics are a prerequisite for Plan 065 verification.

## 3. Acceptance Criteria

- [x] Provider failures and premature stream termination fail explicitly.
- [x] Response content and unknown events follow the specified map-or-reject policy.
- [x] ChatOptions are mapped or rejected.
- [ ] Documentation matches implementation and offline verification passes.
