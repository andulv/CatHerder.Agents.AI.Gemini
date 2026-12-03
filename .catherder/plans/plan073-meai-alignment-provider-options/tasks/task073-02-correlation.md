---
type: task
description: "Task 073-02 - Decouple function name resolution"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T18:55:58+00:00
---
## Required Context

Read [plan073-spec.md](../plan073-spec.md), [plan073-implementation.md](../plan073-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Decouple function name resolution.

## Scope

Implement portable correlation using durable result metadata or a scoped middleware seam supported by the pinned API. Preserve MAF compatibility and retry semantics; separate MAF-specific code from wire mapping. Avoid unbounded or shared caches.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Test direct IChatClient, FunctionInvokingChatClient, MAF and restored state; concurrent independent sessions with identical call IDs cannot leak names; failure/retry and pruning tests pass.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

CI [47178896119](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47178896119): 173/173 unit tests, zero warnings/errors, pack and independent install passed. Baseline test proved standard direct stateful MEAI loop lacks name; new narrow wrapper preserves result names in streaming/nonstreaming and persisted metadata. No global cache. Independent review pending; approval-specific paths not verified, MAF bridge remains.

## Reviewer Verification

## Review Notes
