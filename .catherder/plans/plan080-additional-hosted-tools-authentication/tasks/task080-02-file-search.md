---
type: task
description: "Task 080-02 - Implement opt-in File Search if viable"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan080-spec.md](../plan080-spec.md), [plan080-implementation.md](../plan080-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Implement opt-in File Search if viable.

## Scope

Use verified hosted-tool descriptor and caller-provided corpus IDs; map results/citations through 075; prefer official store lifecycle APIs if necessary, otherwise separate minimal client with explicit ownership. Do not provision stores automatically.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Wire/response/serialization tests, invalid/cross-scope ID handling and no automatic resource operations; record no-go if API or standard contract cannot support feature safely.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
