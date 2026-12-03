---
type: task
description: "Propagate provider failures and incomplete streams"
status: implemented
created: 2026-12-03T18:31:00+01:00
updated: 2026-12-03T18:32:51+01:00
---
## Required Context

Read plan066-spec.md, plan066-implementation.md, the audit and issue #3.

## Objective

Propagate provider failures and incomplete streams.

## Scope

Map explicit failure/unknown terminal statuses; throw GeminiApiException for stream provider errors with details. Require terminal stream completion (including requires_action). Keep partial updates already yielded; prevent pruning on failure. Test both status formats, numeric provider errors, unknown status and premature EOF.

## Steps

1. Inspect the existing code and relevant API contract.
2. Implement the scoped behavior.
3. Add or update focused offline regression tests.

## Verification

Run standalone .NET 11 CI and record actual results. Do not call the live API without credentials.

---

# Execution

## Executor Notes

Starting with failure propagation; current Google streaming docs describe terminal interaction.requires_action as well as interaction.completed. Missing non-streaming status remains compatible with historical fixtures. No changes to other options or content mapping in this task.

## Executor Verification

CI [47163524409](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47163524409), commit `edd53f2`: 117/117 unit tests passed (nine additional cases), .NET 11 build with zero warnings/errors and pack succeeded. New tests verify provider failure details, partial text before error, requires_action terminal event and premature EOF. No live API calls. Independent reviewer acceptance pending.

## Reviewer Verification

## Review Notes
