---
type: task
description: "Task 076-02 - Map hosted-file references"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan076-spec.md](../plan076-spec.md), [plan076-implementation.md](../plan076-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Map hosted-file references.

## Scope

Map valid MEAI HostedFileContent or explicit provider references to verified input parts, with file ID/URI and MIME validation. Preserve metadata and prohibit silent inline download/reupload. Handle errors and unsupported function-result references explicitly.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Capture wire for image/PDF/audio/video references where supported; reject wrong IDs, missing types, unsupported roles and invalid combinations before HTTP; no network file fetching.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
