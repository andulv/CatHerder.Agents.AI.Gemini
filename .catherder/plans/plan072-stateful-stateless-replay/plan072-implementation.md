---
type: plan-implementation
description: "Plan 072 - execute stateful and stateless execution with lossless replay"
status: active
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:02:15+00:00
---
# Plan 072 Implementation — Stateful and stateless execution with lossless replay

## 0. Required Context

Read [plan072-spec.md](plan072-spec.md), the prompt and project instructions. See the [next-phase index](../next-phase-roadmap.md) for the corresponding GitHub issue and cross-plan dependencies.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `in-progress` | [Task P072-T01: Establish state and replay contract](tasks/task072-01-state-contract.md) |
| `not-started` | [Task P072-T02: Implement explicit conversation-state policy](tasks/task072-02-state-policy.md) |
| `not-started` | [Task P072-T03: Preserve and replay provider steps](tasks/task072-03-durable-replay.md) |
| `not-started` | [Task P072-T04: Verify state modes through MEAI and MAF](tasks/task072-04-state-integration.md) |

## 2. Task Parallelism

071 first; coordinate option and metadata contracts with 073. Within this plan, run T01 first; later implementation tasks depend on its evidence. Execute in order unless the orchestrator confirms independent scope and no conflicting files. The final task depends on all applicable preceding tasks. If contract evidence invalidates the scope, return to planning or record the explicit no-go; do not claim implementation of an unsupported capability.

## 3. Acceptance Criteria

- [ ] Explicit stateful/stateless policy with backward-compatible stateful default.
- [ ] Durable lossless provider-step metadata through MEAI JSON serialization.
- [ ] Correct continuation, branching and tool loops without relying on an ambient MAF session in stateless mode.
- [ ] Each task's verification evidence is recorded, with unsupported or unrun live paths stated explicitly.
- [ ] Offline regression tests, build and package verification pass; public API and compatibility changes are documented.
- [ ] Independent review accepts the work before completion.
