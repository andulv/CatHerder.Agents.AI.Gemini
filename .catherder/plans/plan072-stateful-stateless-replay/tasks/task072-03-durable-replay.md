---
type: task
description: "Task 072-03 - Preserve and replay provider steps"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:09:05+00:00
---
## Required Context

Read [plan072-spec.md](../plan072-spec.md), [plan072-implementation.md](../plan072-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Preserve and replay provider steps.

## Scope

Preserve required original provider steps and signatures in durable metadata; reconstruct exact replay order after AIJsonUtilities round trips. Rebuild local function-result names from transcript/metadata. Validate foreign-provider history, missing opaque data and old stored history; define explicit fallback/rejection rules.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Serialize, reload, branch and replay mixed content and parallel calls; compare captured wire steps with original fixtures; verify no lost signatures or duplicate tool calls.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

CI [47181494032](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47181494032): 207/207 offline unit tests passed, zero warnings/errors, pack and independent install passed; 12 credential-gated integration tests skipped. Exact nonstream replay and strict documented SSE step assembly round-trip through MEAI JSON, direct standard MEAI tool loops and real MAF tool loops and two-turn sessions. Reject incompatible mode/model/continuation ID, missing raw history, unmatched results and ambiguous/incomplete steps. No claim of live provider acceptance; additional annotation/media delta forms require later work. No live calls or parent changes. Independent review pending.

## Reviewer Verification

## Review Notes
