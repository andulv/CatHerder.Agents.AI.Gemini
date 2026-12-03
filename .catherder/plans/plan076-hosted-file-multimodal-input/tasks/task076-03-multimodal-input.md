---
type: task
description: "Task 076-03 - Extend video and media-resolution input"
status: in-progress
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:26:02+00:00
---
## Required Context

Read [plan076-spec.md](../plan076-spec.md), [plan076-implementation.md](../plan076-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Extend video and media-resolution input.

## Scope

Implement verified inline/reference video and typed media-resolution settings with clear precedence and model limits. Revisit movable function-result media strategy without changing existing semantics unexpectedly.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Offline fixtures cover all supported input roles/media types, unsupported content, override precedence and large payload boundaries; existing image/PDF/audio tests pass.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
