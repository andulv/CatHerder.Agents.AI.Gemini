---
type: task
description: "Task 070-02 — add a supplemental official Google.GenAI IChatClient path"
status: implemented
created: 2026-11-28T04:04:00+01:00
updated: 2026-12-03T19:02:27+01:00
---
## Required Context
- `nuget-manager`
- `plan-task-standards`
- `gemini-api-dev`
- Approved T01 contract.

## Objective

Expose Google.GenAI's official GenerateContent-backed `IChatClient` adapter through explicit package APIs without replacing or mutating the Interactions client.

## Scope

Direct package/reference work, narrow extension/factory APIs, unit tests, and README API examples. Exclude Interactions internals and parent CatHerder integration.

## Steps

1. Verify and add Google.GenAI as a direct package dependency with `dotnet add package`.
2. Add clearly named APIs over official `AsIChatClient()` functionality; avoid copying SDK conversion logic.
3. Define and test ownership/disposal for caller-provided `Client`/`Models` versus factory-created clients.
4. Add offline mapping/metadata tests and explicit unsupported-content checks.
5. Keep existing Interactions examples and defaults unchanged.

## Verification

- `dotnet build` and unit tests pass with 0 warnings/errors.
- Public APIs do not mention or imply Interactions replacement.
- Disposal and unsupported-content tests pass.
- `dotnet pack` succeeds and package contents include the new public API without unintended DTO exposure.

---

# Execution

## Executor Notes

## Executor Verification

CI [47169091079](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47169091079): 147/147 unit tests, build 0 warnings/errors, pack passed. The exact pinned SDK is used. Offline HTTP mapping, lifecycle and ownership tests passed. No live calls; collective review pending.

## Reviewer Verification

## Review Notes
