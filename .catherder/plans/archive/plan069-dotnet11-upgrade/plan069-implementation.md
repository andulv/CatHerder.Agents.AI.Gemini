---
type: plan-implementation
description: "Plan 069 - execute the .NET 11 and MAF compatibility upgrade"
status: active
created: 2026-11-27T01:54:58+01:00
updated: 2026-11-27T02:16:00+01:00
---
# Plan 069 Implementation — .NET 11 Upgrade

## 0. Required Context

- Spec: `plan069-spec.md`
- `plan-task-standards`
- `nuget-manager`
- Parent Plan 246

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P069-T01: upgrade framework and package compatibility](tasks/task069-01-upgrade-net11.md) |

## 2. Task Parallelism

Single task; depends on the parent integration worktree providing SDK 11.0.100 and refreshed package pins.

## 3. Acceptance Criteria

- [ ] All active projects target `net11.0`.
- [ ] Build, unit tests, and pack pass under .NET 11.
- [ ] No paid Gemini live call is required for acceptance.
