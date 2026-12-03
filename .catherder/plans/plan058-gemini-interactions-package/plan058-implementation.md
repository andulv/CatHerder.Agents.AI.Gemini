---
type: plan-implementation
description: "Plan 058 - finish standalone package release readiness"
status: active
created: 2026-05-06T17:42:54+02:00
updated: 2026-12-03T19:04:00+01:00
---
# Plan 058 Implementation — Remaining Publication Readiness

## 0. Required Context

Read plan058-spec.md and the preserved historical plan in data/legacy-plan058.md. T01–T24 are historical completed extraction tasks; do not reconstruct or alter their records. Issue #6 tracks T25–T28.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P058-T25: Standalone CI](tasks/task058-25-standalone-ci.md) |
| `in-progress` | [Task P058-T26: Verify package contents and independent consumer](tasks/task058-26-package-install.md) |
| `in-progress` | [Task P058-T27: Release metadata and checklist](tasks/task058-27-release-readiness.md) |
| `in-progress` | [Task P058-T28: Compatibility and limitations](tasks/task058-28-compatibility-docs.md) |

## 2. Task Parallelism

T25 provides CI. T26, T27 and T28 can be verified together because they affect the same package artifact. Coordinate T26 with Plan 070 T04.

## 3. Acceptance Criteria

- [x] Standalone CI restores, builds, tests and packs.
- [ ] Fresh package has the intended content/dependencies and installs in an independent consumer.
- [ ] Preview metadata, changelog and release checklist exist.
- [ ] README describes both adapters, compatibility and limitations.
- [ ] Publication and parent integration remain explicitly gated.
