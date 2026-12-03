---
type: plan-implementation
description: "Map Gemini hosted tools to MEAI content types"
status: active
created: 2026-12-03T18:26:00+01:00
updated: 2026-12-03T18:26:00+01:00
---
# Plan 067 Implementation

## 0. Required Context

Read plan067-spec.md, data/findings-2026-10-29.md and issue #2. Use MEAI 10.11.x content classes. Check the official Google.GenAI mappings and Google's Interactions streaming documentation.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `in-progress` | [Task P067-T01: Map hosted tools, replay and persistence](tasks/task067-01-hosted-tool-content.md) |

## 2. Task Parallelism

One task to keep the response, SSE and replay contract consistent.

## 3. Acceptance Criteria

- [ ] Map built-in calls/results to dedicated or base MEAI tool types with correlated IDs.
- [ ] Preserve durable metadata and raw representation; test JSON round trips.
- [ ] Accumulate hosted-tool stream payload until step completion; test stream parity.
- [ ] Explicitly omit hosted-tool content from assistant replay; retain local tool-role validation.
- [ ] Update documentation, offline tests and gated live assertions; verify build and tests.
