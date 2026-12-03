---
type: task
description: "Task 072-01 - Establish state and replay contract"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:04:04+00:00
---
## Required Context

Read [plan072-spec.md](../plan072-spec.md), [plan072-implementation.md](../plan072-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Establish state and replay contract.

## Scope

Read current Google Interactions reference and MEAI FunctionInvokingChatClient/MAF history semantics. Produce wire fixtures and a matrix for store, IDs, thought signatures, hosted steps, local function calls/results and model switching. Decide supported combinations and explicit rejection rules.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Contract matrix distinguishes documented, mock-tested and live-tested behavior; no unsupported combination is silently accepted.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

Plan 073 contract and portable middleware are verified. Google streaming documentation explicitly says terminal interaction.completed does not include steps, so stateless streaming requires strict assembly of each step, preserving opaque signatures. MEAI ChatResponseExtensions scopes update.AdditionalProperties to the message when MessageId is set. Implement opt-in stateless replay with a versioned envelope, full input array, exact non-streaming output steps, and a strict stream accumulator. Reject ambiguous delta shapes and foreign/missing replay envelopes; no fallback to stateful.

## Executor Verification

Google multi-turn, signature and streaming documentation and pinned MEAI aggregation source support the contract in data/state-replay-contract.md. Exact server acceptance remains gated; implementation verifies documented shapes offline. Terminal events do not include complete steps; strict accumulator required.

## Reviewer Verification

## Review Notes
