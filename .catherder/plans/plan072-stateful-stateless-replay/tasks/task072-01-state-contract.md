---
type: task
description: "Task 072-01 - Establish state and replay contract"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan072-spec.md](../plan072-spec.md), [plan072-implementation.md](../plan072-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Establish state and replay contract.

## Scope

Read current Google Interactions reference and MEAI FunctionInvokingChatClient/MAF history semantics. Produce wire fixtures and a matrix for store, IDs, thought signatures, hosted steps, local function calls/results and model switching. Decide supported combinations and explicit rejection rules.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Contract matrix distinguishes documented, mock-tested and live-tested behavior; no unsupported combination is silently accepted.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
