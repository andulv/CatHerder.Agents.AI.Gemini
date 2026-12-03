---
type: task
description: "Task 071-02 - Correct stream text and call finalization"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan071-spec.md](../plan071-spec.md), [plan071-implementation.md](../plan071-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Correct stream text and call finalization.

## Scope

Accept valid empty/whitespace text without discarding characters; accumulate complete local arguments until authoritative step completion; reject malformed/incomplete arguments and conflicting IDs. Handle duplicate terminal/step events without duplicate calls. Keep incremental text delivery and cancellation.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Assert exact concatenated text including spaces and line breaks, exactly one function call with final arguments, no call before completion, and failure on malformed terminal state; existing pruning and hosted-tool tests pass.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
