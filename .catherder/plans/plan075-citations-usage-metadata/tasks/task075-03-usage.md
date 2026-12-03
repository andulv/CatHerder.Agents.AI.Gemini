---
type: task
description: "Task 075-03 - Extend usage accounting"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan075-spec.md](../plan075-spec.md), [plan075-implementation.md](../plan075-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Extend usage accounting.

## Scope

Map documented per-modality and grounding/tool usage to standard UsageDetails or AdditionalCounts; preserve long counts where API permits. Handle missing values and final cumulative snapshots without double counting.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Assert exact usage values for mixed modalities, thought/cache/tool counts, repeated terminal snapshots, missing fields and invalid numeric data; aggregation through MEAI tool loops verified.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
