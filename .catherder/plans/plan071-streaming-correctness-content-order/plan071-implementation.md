---
type: plan-implementation
description: "Plan 071 - execute streaming correctness and content ordering"
status: active
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T18:48:40+00:00
---
# Plan 071 Implementation — Streaming correctness and content ordering

## 0. Required Context

Read [plan071-spec.md](plan071-spec.md), the prompt and project instructions. See the [next-phase index](../next-phase-roadmap.md) for the corresponding GitHub issue and cross-plan dependencies.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P071-T01: Reproduce and characterize streaming defects](tasks/task071-01-reproduce.md) |
| `implemented` | [Task P071-T02: Correct stream text and call finalization](tasks/task071-02-stream-finalization.md) |
| `implemented` | [Task P071-T03: Preserve ordered content and finish semantics](tasks/task071-03-response-order.md) |
| `in-progress` | [Task P071-T04: Verify protocol and MAF tool-loop regression](tasks/task071-04-contract-regression.md) |

## 2. Task Parallelism

None. Establish this as the first implementation baseline. Within this plan, run T01 first; later implementation tasks depend on its evidence. Execute in order unless the orchestrator confirms independent scope and no conflicting files. The final task depends on all applicable preceding tasks. If contract evidence invalidates the scope, return to planning or record the explicit no-go; do not claim implementation of an unsupported capability.

## 3. Acceptance Criteria

- [ ] Lossless ordered text, reasoning, media and tool records in both response paths.
- [ ] One complete local function call per provider call ID; no premature execution.
- [ ] Consistent finish reasons and protocol failure behavior without changing model text.
- [ ] Each task's verification evidence is recorded, with unsupported or unrun live paths stated explicitly.
- [ ] Offline regression tests, build and package verification pass; public API and compatibility changes are documented.
- [ ] Independent review accepts the work before completion.
