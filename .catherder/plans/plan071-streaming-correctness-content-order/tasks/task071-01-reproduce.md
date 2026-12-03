---
type: task
description: "Task 071-01 - Reproduce and characterize streaming defects"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T18:46:18+00:00
---
## Required Context

Read [plan071-spec.md](../plan071-spec.md), [plan071-implementation.md](../plan071-implementation.md), project instructions and any earlier task evidence. Check the actual current implementation and dependency contracts before modifying source.

## Objective

Reproduce and characterize streaming defects.

## Scope

Inspect current reducer and request/response mapping; create failing regression fixtures before fixes. Cover standalone whitespace, empty text, fragmented Unicode/UTF-8, arbitrary network chunk boundaries, initial nonempty arguments followed by deltas, repeated step stops, multiple independent calls and interleaved text/image/call content.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Produce the scoped evidence and implementation decision; do not implement later tasks prematurely.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

Record each reproduction and provider-contract reference; distinguish proven defects from rejected hypotheses. Run targeted unit tests and record failures attributable to these cases.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

Baseline regression fixtures cover whitespace and one-byte UTF-8 chunks, initial arguments followed by fragments, replacement snapshots, repeated stop, conflicting call IDs, ordered response/replay, single-use enumeration and synthetic truncation text. Google streaming guide confirms that arguments arrive as JSON string deltas and step.stop completes the step: https://ai.google.dev/gemini-api/docs/streaming. Run baseline CI before the fix.

## Executor Verification

Baseline CI [47177212763](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47177212763), commit b51ef65: build passed, all 149 existing tests passed, all 10 new regression cases failed as expected. Reproduced every suspected defect in the new fixture set, including duplicate and changed call IDs. No live API calls. This is the intentional red baseline; subsequent tasks must restore green CI.

## Reviewer Verification

## Review Notes
