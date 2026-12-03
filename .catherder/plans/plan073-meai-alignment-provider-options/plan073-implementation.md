---
type: plan-implementation
description: "Plan 073 - execute meai alignment, middleware and provider options"
status: active
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 073 Implementation — MEAI alignment, middleware and provider options

## 0. Required Context

Read [plan073-spec.md](plan073-spec.md), the prompt and project instructions. See the [next-phase index](../next-phase-roadmap.md) for the corresponding GitHub issue and cross-plan dependencies.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `not-started` | [Task P073-T01: Audit pinned MEAI and MAF extension points](tasks/task073-01-meai-contract.md) |
| `not-started` | [Task P073-T02: Decouple function name resolution](tasks/task073-02-correlation.md) |
| `not-started` | [Task P073-T03: Implement provider options and controlled request customization](tasks/task073-03-options.md) |
| `not-started` | [Task P073-T04: Align DI, ownership, errors and telemetry](tasks/task073-04-di-errors.md) |
| `not-started` | [Task P073-T05: Verify portable public API and migration](tasks/task073-05-compatibility.md) |

## 2. Task Parallelism

071 baseline; coordinate public state policy with 072. T01/T02 may start before 072 implementation. Within this plan, run T01 first; later implementation tasks depend on its evidence. Execute in order unless the orchestrator confirms independent scope and no conflicting files. The final task depends on all applicable preceding tasks. If contract evidence invalidates the scope, return to planning or record the explicit no-go; do not claim implementation of an unsupported capability.

## 3. Acceptance Criteria

- [ ] Portable function-result correlation and explicit compatibility path for MAF.
- [ ] Typed defaults and per-request overrides with documented precedence; controlled raw customization.
- [ ] DI/HttpClientFactory integration, service metadata, consistent exception classification and standard telemetry hooks.
- [ ] Each task's verification evidence is recorded, with unsupported or unrun live paths stated explicitly.
- [ ] Offline regression tests, build and package verification pass; public API and compatibility changes are documented.
- [ ] Independent review accepts the work before completion.
