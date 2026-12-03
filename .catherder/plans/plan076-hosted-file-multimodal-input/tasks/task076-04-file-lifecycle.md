---
type: task
description: "Task 076-04 - Test reusable upload/reference workflow"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:29:45+00:00
---
## Required Context

Read [plan076-spec.md](../plan076-spec.md), [plan076-implementation.md](../plan076-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Test reusable upload/reference workflow.

## Scope

Use the official hosted-file adapter with in-memory HTTP, then pass the returned reference into Interactions. Add opt-in live upload/use/delete test with bounded synthetic files and cleanup policy; document cost/expiry/ownership.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Full mock lifecycle works or explicit documented no-go for unsupported reference shape. Record live status and measure request bytes relative to inline data; package checks pass.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

CI [47184998246](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47184998246), implementation ae14356: 230/230 unit tests passed, 0 build warnings/errors, synthetic benchmark and independent package install passed. All 13 credential-gated live tests skipped. Mock official SDK upload, persisted reference reuse and caller-owned deletion verified. Hosted-file and video function-result support remain explicit no-go; live model/MIME/resolution compatibility is not claimed.

## Reviewer Verification

## Review Notes
