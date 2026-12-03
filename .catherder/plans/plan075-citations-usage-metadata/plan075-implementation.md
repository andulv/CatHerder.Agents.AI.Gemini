---
type: plan-implementation
description: "Plan 075 - execute citations, annotations and complete usage metadata"
status: active
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:23:09+00:00
---
# Plan 075 Implementation — Citations, annotations and complete usage metadata

## 0. Required Context

Read [plan075-spec.md](plan075-spec.md), the prompt and project instructions. See the [next-phase index](../next-phase-roadmap.md) for the corresponding GitHub issue and cross-plan dependencies.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P075-T01: Inspect annotation and usage contracts](tasks/task075-01-annotation-contract.md) |
| `implemented` | [Task P075-T02: Map citations and grounding metadata](tasks/task075-02-annotations.md) |
| `implemented` | [Task P075-T03: Extend usage accounting](tasks/task075-03-usage.md) |
| `implemented` | [Task P075-T04: Verify attribution and accounting](tasks/task075-04-metadata-validation.md) |

## 2. Task Parallelism

071 ordered content; coordinate durable metadata with 072/073. Within this plan, run T01 first; later implementation tasks depend on its evidence. Execute in order unless the orchestrator confirms independent scope and no conflicting files. The final task depends on all applicable preceding tasks. If contract evidence invalidates the scope, return to planning or record the explicit no-go; do not claim implementation of an unsupported capability.

## 3. Acceptance Criteria

- [x] Correct MEAI citation/annotation mapping linked to generated text.
- [x] Streaming/non-streaming attribution parity and durable grounding metadata.
- [x] Accurate aggregate, cached, thought, tool-use and supported modality/grounding counts.
- [x] Each task's verification evidence is recorded, with unsupported or unrun live paths stated explicitly.
- [x] Offline regression tests, build and package verification pass; public API and compatibility changes are documented.
- [ ] Independent review accepts the work before completion.
