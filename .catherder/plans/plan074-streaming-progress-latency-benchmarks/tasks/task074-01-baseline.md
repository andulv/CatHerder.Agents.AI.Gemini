---
type: task
description: "Task 074-01 - Define latency metrics and offline streaming benchmark"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:17:06+00:00
---
## Required Context

Read [plan074-spec.md](../plan074-spec.md), [plan074-implementation.md](../plan074-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Define latency metrics and offline streaming benchmark.

## Scope

Create a small repeatable harness with delayed/chunked fake endpoints, tool loops and representative text/media sizes. Capture first headers/event/reasoning/text/complete tool call, inter-update gaps, total duration, allocations and wire bytes; separate client and provider time.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Deterministic harness verifies expected event ordering and injected delays; output machine-readable JSON, commands and baseline on pinned dependencies.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

Plan 071/073/072 verified. Use actual Interactions and official Google.GenAI adapters, a sequential benchmark harness, synthetic delayed chunked HTTP and optional bounded live tests. Separate consumer update metrics from transport-internal metrics (only Interactions exposes them). No measured live speedup claim.

## Executor Verification

CI run [47182707347](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47182707347), code `08006c8`: 210/210 unit tests passed; 0 build warnings/errors; 12 credential-gated live tests skipped; 18 synthetic benchmark samples passed; independent package install passed. No live requests.

See [latency evidence and host handoff](../data/latency-evidence.md).

## Reviewer Verification

## Review Notes
