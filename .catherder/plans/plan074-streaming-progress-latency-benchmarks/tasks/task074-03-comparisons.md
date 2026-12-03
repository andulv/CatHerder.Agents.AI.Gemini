---
type: task
description: "Task 074-03 - Compare native transports and report measurements"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:17:06+00:00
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

Added a sequential benchmark console with actual Interactions and official SDK adapters, synthetic text/tool/media scenarios, 15ms header delay and 12ms per-frame delays with small reads. Same prompt/tools, alternating adapter order, JSONL samples/median/range and bounded opt-in live mode. Report missing provider-internal metrics as null; synthetic event counts differ so do not interpret timings as provider comparison. CI runs three repetitions and uploads JSONL.

## Executor Verification

CI run [47182707347](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47182707347), code `08006c8`: 210/210 unit tests passed; 0 build warnings/errors; 12 credential-gated live tests skipped; 18 synthetic benchmark samples passed; independent package install passed. No live requests.

See [latency evidence and host handoff](../data/latency-evidence.md).

## Reviewer Verification

## Review Notes
