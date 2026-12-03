---
type: task
description: "Task 078-02 - Expose verified tier and cache controls"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan078-spec.md](../plan078-spec.md), [plan078-implementation.md](../plan078-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Expose verified tier and cache controls.

## Scope

Use 073 typed options; map supported service tiers, preserve default omitted tier; expose relevant cache identifiers only if supported. Document stable instructions/tool catalogue order and cached-token measurement.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Wire tests prove default unchanged, opt-in correctly mapped, invalid overrides fail and usage remains accurate.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
