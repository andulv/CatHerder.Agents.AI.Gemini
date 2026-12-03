---
type: task
description: "Task 078-03 - Benchmark connection and serialization alternatives"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan078-spec.md](../plan078-spec.md), [plan078-implementation.md](../plan078-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Benchmark connection and serialization alternatives.

## Scope

Measure existing vs candidate UTF-8 serialization, stream JSON parsing, HTTP connection reuse/HTTP version, per-frame allocations, clone retention and inactivity timeout using 074 fixtures.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Report repeated allocation/latency/bytes results with environment and correctness checks; choose only justified changes; no fabricated live improvements.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
