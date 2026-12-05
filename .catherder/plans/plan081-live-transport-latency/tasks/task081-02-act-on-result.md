---
type: task
description: "Task 081-02 - Act on the live comparison: remove or make opt-in a costly default, or record the gap as the API's"
status: implemented
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-05T04:35:00+01:00
---
## Required Context

Read `../plan081-spec.md`, `../plan081-implementation.md`, T01's execution record and its data,
plan 073's option contract (`MapChatOptionsToGenerationConfig`, `MapThinkingLevel`) and project
instructions. Confirm the owner's disposition of T01's outcome before changing a default.

## Objective

Turn T01's numbers into one of the three outcomes in spec §3, with the smallest change that
achieves it.

## Scope

Included, depending on the outcome: (a) if `thinking_summaries: "auto"` or an unset default
`thinking_level` costs latency on Interactions, stop sending it by default (or send it only when
the host asks), with a unit test on the request shape and a compatibility note; (b) if the gap is
the API's, record the numbers in plan 074's evidence file and change nothing; (c) if the gap is
within the measured variance band, record that and change nothing. In every case: link the live
table from plan 074's `latency-evidence.md`, update the next-phase index, and write the parent's
handoff note (what CatHerder would gain or lose per transport, with the n).

Excluded: switching the parent's transport; new public options beyond what (a) needs.

## Steps

1. Decide the outcome with the owner from T01's summary.
2. Apply the change for the decided outcome; add or adjust tests.
3. Update the evidence file, the index and the handoff note; run the gates.

## Verification

- For (a): a unit test asserts the Interactions request body for a default call, and another for
  a call that explicitly asks for summaries; the README states the new default.
- For (b) and (c): the evidence file shows the live table with n and the chosen wording; no code
  diff beyond docs.
- `dotnet build -c Release`, `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release`,
  `bash scripts/verify-package.sh` pass.
- Independent review accepts the outcome before completion.

---

Everything above this line is the task specification. Everything below is the
execution record.

# Execution

## Executor Notes
By: pi (claude-sonnet-4.6) @ 2026-12-05T04:35:00+01:00

- Owner's summaries disposition remains: make them opt-in. `IncludeThinkingSummaries = null`
  now omits `thinking_summaries`, `true` sends `"auto"`, and `false` sends `"none"`.
- Do **not** change storage default. Six-path evidence attributes the seconds-scale gap to
  provider-default Interactions persistence (`store` omitted) versus stateless GenerateContent,
  not to adapters/MAF. `store:false` already exists as an explicit host choice but changes
  `previous_interaction_id`, replay and retention semantics, so changing it globally is not a
  safe performance-only cleanup.
- Request-shape tests cover unset/true/false and override precedence. README, CHANGELOG,
  plan074 live-evidence link, next-phase index and the six-path parent handoff state the
  distinction between stateful and stateless latency.
- Outcome: apply package-owned summary-default cleanup; record the storage/API behavior for the
  parent. Interactions remains the default. GenerateContent is not silently selected and is not
  claimed equivalent in state/retention features.

## Executor Verification
By: pi (claude-sonnet-4.6) @ 2026-12-05T04:35:00+01:00

- `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release` — 259/259 passed.
- `dotnet build -c Release` — 0 warnings/errors.
- `bash scripts/verify-package.sh` — independent package install passed.
- Six-path fixture matrices after the request-shape change: 36/36 for provider-default storage
  and 36/36 for `store:false`; explicit benchmark summary settings remain wire-matched.
- Plan/task validator — 0 errors/warnings.


## Reviewer Verification

## Review Notes
