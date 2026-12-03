---
type: task
description: "Task 073-05 - Verify portable public API and migration"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:02:15+00:00
---
## Required Context

Read [plan073-spec.md](../plan073-spec.md), [plan073-implementation.md](../plan073-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Verify portable public API and migration.

## Scope

Document factory/extension usage, optional MAF bridge, state and options contract; test all public APIs in independent package consumer.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Build/test/pack/install pass; no ambiguous AsAIAgent extensions or unplanned source breaks; migration guidance and remaining live tests recorded.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

CI [47180151959](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47180151959): 189/189 unit tests, zero warnings/errors, independent package consumer passed with actual IHttpClientFactory and MEAI OpenTelemetry middleware, 11 credential-gated live tests skipped. The full DI implementation is a host dependency, not a production provider dependency; tests and scratch consumer use Microsoft.AspNetCore.App. MAF bridge is retained; the portable wrapper covers ordinary invocation, not approval paths. Arbitrary raw factories are explicitly rejected in favor of validated typed options. No live API calls or parent changes. Independent review pending.

## Reviewer Verification

## Review Notes
