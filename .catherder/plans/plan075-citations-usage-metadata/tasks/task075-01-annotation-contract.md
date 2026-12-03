---
type: task
description: "Task 075-01 - Inspect annotation and usage contracts"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan075-spec.md](../plan075-spec.md), [plan075-implementation.md](../plan075-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Inspect annotation and usage contracts.

## Scope

Collect documented or sanitized fixtures for search, URL context, citations and usage across both transports. Establish offset units, source association, incremental versus final metadata and MEAI annotation support.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Matrix lists each supported field, portable mapping, fallback and uncertainty; evidence includes exact pinned API types.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
