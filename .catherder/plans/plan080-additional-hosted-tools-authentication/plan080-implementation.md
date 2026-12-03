---
type: plan-implementation
description: "Plan 080 - execute additional hosted tools and authentication"
status: active
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 080 Implementation — Additional hosted tools and authentication

## 0. Required Context

Read [plan080-spec.md](plan080-spec.md), the prompt and project instructions. See the [next-phase index](../next-phase-roadmap.md) for the corresponding GitHub issue and cross-plan dependencies.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `not-started` | [Task P080-T01: Assess hosted tool and authentication gaps](tasks/task080-01-capability-gates.md) |
| `not-started` | [Task P080-T02: Implement opt-in File Search if viable](tasks/task080-02-file-search.md) |
| `not-started` | [Task P080-T03: Implement supported authentication and endpoint options](tasks/task080-03-authentication.md) |
| `not-started` | [Task P080-T04: Document decisions and verify package](tasks/task080-04-hosted-tool-review.md) |

## 2. Task Parallelism

073 configuration/auth boundary, 075 annotations, 076 hosted files and 077 lifecycle where applicable. Within this plan, run T01 first; later implementation tasks depend on its evidence. Execute in order unless the orchestrator confirms independent scope and no conflicting files. The final task depends on all applicable preceding tasks. If contract evidence invalidates the scope, return to planning or record the explicit no-go; do not claim implementation of an unsupported capability.

## 3. Acceptance Criteria

- [ ] File Search/RAG compatibility assessment and opt-in support if viable.
- [ ] Verified Interactions authentication/endpoint support or explicit no-go for Vertex.
- [ ] Documented go/no-go decisions for provider MCP, Computer Use and managed agents.
- [ ] Each task's verification evidence is recorded, with unsupported or unrun live paths stated explicitly.
- [ ] Offline regression tests, build and package verification pass; public API and compatibility changes are documented.
- [ ] Independent review accepts the work before completion.
