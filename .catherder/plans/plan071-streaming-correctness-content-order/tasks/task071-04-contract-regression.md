---
type: task
description: "Task 071-04 - Verify protocol and MAF tool-loop regression"
status: implemented
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T20:31:00+01:00
---
## Required Context

Read [plan071-spec.md](../plan071-spec.md), [plan071-implementation.md](../plan071-implementation.md), project instructions and any earlier task evidence. Use the evidence and decisions from earlier tasks; do not assume unverified API support.

## Objective

Verify protocol and MAF tool-loop regression.

## Scope

Exercise both response paths through MAF and direct clients; check terminal event/EOF behavior, no premature name pruning, cancellation, and error paths. Coordinate exception taxonomy with 073 rather than changing it twice.

## Steps

1. Inspect the relevant current code and pinned API contract. Record assumptions and reproduce behavior with focused fixtures.
2. Implement only the scoped change using the preceding task evidence; keep the existing default behavior unless the spec explicitly requires a fix.
3. Add or update the relevant tests, fixtures or benchmark evidence and documentation. Record any unsupported capability or remaining blocker.

## Verification

All offline unit tests and package verification pass; record targeted regression results and any gated live schema checks.

Run `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`, and the applicable `bash scripts/verify-package.sh` package gate. Record the commit, CI run, test counts, warnings/errors, and skipped live checks. If a new feature is unsupported, record the evidence and an explicit no-go instead of pretending parity.

---

# Execution

## Executor Notes

Added direct mixed-media ordering parity, incomplete/filtered call suppression, duplicate terminal usage, late/malformed arguments and non-stream duplicate call validation, unsupported role and real MAF tool loops in both modes. Tightened terminal fallback to requires_action only for unfinished local calls. Existing Plan 065 retry/cancellation tests remain in the suite. README and changelog updated.

## Executor Verification

Final CI [47178029520](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47178029520), commit 72f640f: 169/169 unit tests, zero build warnings/errors, pack and independent consumer passed. 11 credential-gated integration tests skipped. All new regression cases passed, including actual MAF tool loops. Independent review remains pending. No parent changes or live calls.

CI [47178029520](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47178029520), commit 72f640f: 169/169 unit tests passed, 0 warnings/errors, package and independent install passed, 11 live tests skipped. All 20 new cases passed, including real MAF two-call loops in both modes. Existing retry, failure and cancellation tests passed. Terminal fallback is restricted to requires_action. Independent review and live checks remain pending. HTTP error unification remains with Plan 073.

## Reviewer Verification

## Review Notes
