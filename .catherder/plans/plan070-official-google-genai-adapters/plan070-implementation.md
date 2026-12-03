---
type: plan-implementation
description: "Plan 070 - implement supplemental official Google.GenAI chat and hosted-file adapters"
status: active
created: 2026-11-28T04:04:00+01:00
updated: 2026-12-03T19:01:00+01:00
---
# Plan 070 Implementation — Official Google.GenAI Adapters

## 0. Required Context

- Spec: `plan070-spec.md`
- `plan-task-standards`
- `nuget-manager`
- `gemini-api-dev`
- `gemini-interactions-api`
- Project instructions and `project-status-roadmap.md`

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P070-T01: establish the adapter parity and API contract](tasks/task070-01-parity-contract.md) |
| `in-progress` | [Task P070-T02: add the official GenerateContent chat adapter](tasks/task070-02-official-chat-adapter.md) |
| `in-progress` | [Task P070-T03: add the hosted-file adapter](tasks/task070-03-hosted-file-adapter.md) |
| `not-started` | [Task P070-T04: verify, document, and package the supplemental APIs](tasks/task070-04-verify-and-document.md) |

## 2. Task Parallelism

T01 runs first and owns the go/no-go compatibility decision. T02 depends on T01. T03 depends on T01 but may run after or in parallel with T02 if their package/public API changes do not conflict. T04 depends on all implemented tasks and includes the final package/live-test gap record. If T01 finds no viable supplemental path, return to planning rather than forcing T02/T03.

## 3. Acceptance Criteria

- [x] The parity matrix distinguishes Interactions behavior from official adapter behavior without unsupported equivalence claims.
- [ ] The package offers a clearly named supplemental official `IChatClient` path where parity permits.
- [ ] The package offers Google hosted-file access through `IHostedFileClient` without custom upload/download duplication.
- [ ] Existing Interactions behavior and APIs remain unchanged and remain the default in existing package examples.
- [ ] Offline unit tests and package build/pack pass; live-test status is explicitly recorded.
