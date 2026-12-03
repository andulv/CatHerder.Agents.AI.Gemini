---
type: task
description: "Task 075-01 - Inspect annotation and usage contracts"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:23:09+00:00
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

CI [47184096814](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47184096814), code b828ea3: 216/216 unit tests, zero build warnings/errors, 18 synthetic benchmarks, independent package installation passed; 12 credential-gated live tests skipped. The first compile revealed experimental MEAI modality counters; stable AdditionalCounts is used instead. Late citations require explicit restoration after MEAI aggregation. Ambiguous offsets remain raw metadata. No live attribution/billing comparison.

See [contract evidence](../data/contract-evidence.md).

## Reviewer Verification

## Review Notes
