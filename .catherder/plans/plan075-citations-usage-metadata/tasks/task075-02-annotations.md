---
type: task
description: "Task 075-02 - Map citations and grounding metadata"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:23:09+00:00
---
## Required Context

Read [plan075-spec.md](../plan075-spec.md), [plan075-implementation.md](../plan075-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Map citations and grounding metadata.

## Scope

Associate citations with original TextContent or standard MEAI annotation types; preserve source identifiers and provider metadata through serialization. Handle delayed stream citations without fabricating spans.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Fixtures cover multiple sources, overlapping spans, Unicode, absent/invalid offsets and persisted reload; verify equivalent attribution for stream/nonstream.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

## Executor Verification

CI [47184096814](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47184096814), code b828ea3: 216/216 unit tests, zero build warnings/errors, 18 synthetic benchmarks, independent package installation passed; 12 credential-gated live tests skipped. The first compile revealed experimental MEAI modality counters; stable AdditionalCounts is used instead. Late citations require explicit restoration after MEAI aggregation. Ambiguous offsets remain raw metadata. No live attribution/billing comparison.

See [contract evidence](../data/contract-evidence.md).

## Reviewer Verification

## Review Notes
