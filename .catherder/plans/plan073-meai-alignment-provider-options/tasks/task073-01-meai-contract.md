---
type: task
description: "Task 073-01 - Audit pinned MEAI and MAF extension points"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan073-spec.md](../plan073-spec.md), [plan073-implementation.md](../plan073-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Audit pinned MEAI and MAF extension points.

## Scope

Compare IChatClient, GetService, ChatOptions, RawRepresentationFactory, FunctionInvokingChatClient result generation, DI, telemetry and error behavior against official adapters. Test a stateful direct MEAI tool loop without MAF ambient context.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Record actual package APIs and failing/passing direct tool loop. Choose minimal design with explicit compatibility and ownership contract.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
