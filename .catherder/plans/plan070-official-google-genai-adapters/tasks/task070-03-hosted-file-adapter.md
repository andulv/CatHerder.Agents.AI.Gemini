---
type: task
description: "Task 070-03 — expose Google hosted files through the official IHostedFileClient adapter"
status: not-started
created: 2026-11-28T04:04:00+01:00
updated: 2026-11-28T04:04:00+01:00
---
## Required Context
- `nuget-manager`
- `plan-task-standards`
- `gemini-api-dev`
- Approved T01 contract and T02 package state if shared.

## Objective

Expose the official Google.GenAI Files adapter through Microsoft.Extensions.AI `IHostedFileClient`, providing hosted-file lifecycle support without custom upload/download implementations.

## Scope

Narrow factory/extension APIs, offline lifecycle contract tests, README examples, and package/disposal verification. Exclude parent storage policy and Interactions wire changes.

## Steps

1. Add clearly named APIs over `Files.AsIHostedFileClient()`.
2. Define caller-owned versus package-owned client/disposal behavior.
3. Test list/upload/download/delete adapter behavior with a fake/stub boundary that does not call Google.
4. Document supported file lifecycle operations and that current Interactions inline-file policy is unchanged unless a later parent integration consumes hosted IDs.

## Verification

- Unit tests prove official adapter calls and ownership/disposal behavior without live network access.
- Existing Interactions hosted-file rejection remains unchanged and documented.
- Build, tests, and pack pass with no warning suppression or accidental public DTO exposure.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
