---
type: task
description: "Task 072-03 - Preserve and replay provider steps"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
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

## Reviewer Verification

## Review Notes
