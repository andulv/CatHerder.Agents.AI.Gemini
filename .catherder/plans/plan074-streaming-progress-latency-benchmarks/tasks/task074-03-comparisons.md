---
type: task
description: "Task 074-03 - Compare native transports and report measurements"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan074-spec.md](../plan074-spec.md), [plan074-implementation.md](../plan074-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Compare native transports and report measurements.

## Scope

Use same model/prompt/tool fixtures for Interactions and official GenerateContent, with optional comparable Pi/CodeMode results where available. Repeat three or more bounded runs, capture cached tokens, usage, request counts and latency medians/ranges; document transport and caching differences.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Offline benchmark works without credentials; gated live command and report schema exist. Do not claim live speedups without measured data. Record skipped/unavailable runs.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
