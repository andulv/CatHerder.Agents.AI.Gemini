---
type: task
description: "Task 076-01 - Verify Files-to-Interactions reference contract"
status: not-started
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
## Required Context

Read [plan076-spec.md](../plan076-spec.md), [plan076-implementation.md](../plan076-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Verify Files-to-Interactions reference contract.

## Scope

Inspect Google file-input docs and exact wire forms, MIME types, file state/expiry, authentication, URI rules and model limits. Determine supported HostedFileContent mapping and video/media-resolution configuration.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Document tested reference shapes, supported roles and unsupported combinations; gated live probe is optional and must not leave unowned files.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
