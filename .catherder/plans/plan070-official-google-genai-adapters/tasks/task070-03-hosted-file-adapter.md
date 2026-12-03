---
type: task
description: "Task 070-03 — expose Google hosted files through the official IHostedFileClient adapter"
status: implemented
created: 2026-11-28T04:04:00+01:00
updated: 2026-12-03T19:02:27+01:00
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

T02 and T03 can share the same package and tests without changing Interactions. Official adapters borrow the SDK Client. Explicit transfer-of-ownership wrappers dispose it; otherwise the parent SDK owner remains responsible. Hosted file methods retain the MEAI experimental marker.

## Executor Verification

CI [47169091079](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47169091079): 147/147 unit tests, build 0 warnings/errors, pack passed. The exact pinned SDK is used. Offline HTTP mapping, lifecycle and ownership tests passed. No live calls; collective review pending.

## Reviewer Verification

## Review Notes
