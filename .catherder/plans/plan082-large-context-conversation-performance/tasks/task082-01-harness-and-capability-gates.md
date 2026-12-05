---
type: task
description: "Task 082-01 - Extend harness and verify limits, fixtures and budget gates"
status: implemented
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T14:25:00+01:00
---
## Required Context

Read ../plan082-spec.md, ../plan082-implementation.md, Plan 081's evidence and benchmark source, project instructions and plan-task-standards. Follow the approved live budget gates.

## Objective

Prepare a reproducible long-context harness that cannot send unbounded paid requests.

## Scope

Benchmark code, offline tests, corpus manifest, capability and cost preflight. No full live run.

## Steps

1. Add a long-context CLI mode to the existing benchmark. Keep the old matrix and streaming paths unchanged. Require explicit live flag, credentials, model, size(s), repetitions, hard request cap, logical token-exposure cap, USD cap and timeout. Default to offline dry-run.
2. Implement a deterministic corpus generator with versioned seed, varied text, early/middle/late facts and exact expected responses. Add token calibration, target tolerance (suggest ±5% before the verified limit, otherwise document), boundary headroom and request-size checks. Capture target and measured/estimated logical context separately.
3. Extend the three raw paths with comparable setup and follow-ups, retaining actual returned model steps and signatures on replay. Provide the direct chat and agent hooks using Plan 081's paths. Verify store and previous_interaction_id behavior, summaries, output cap, and reasoning on every wire request.
4. Add accounting for setup, each continuation, usage, byte sizes, host residual, process memory/allocations if practical, cleanup and failed/canceled attempts. Add strict budget reservation before dispatch and reject unknown/unbounded next-request cost.
5. Produce a preflight manifest with live model limits, estimated per-size input exposure, current price tiers, cost ranges, and requests. Fetch model metadata or use documented/observed limits as authorized; do not send live inference in the dry-run. Verify before the first paid pilot.
6. Add an offline fixture with synthetic large-size limit/overflow and budget-stop cases, exact tool-result checks, stateful incremental request versus stateless replay checks, and an offline CI smoke run. Do not include large live payloads in CI.

## Verification

- Build, all unit tests, existing Plan 081 matrix and package verification pass.
- Offline tests prove that invalid options, unknown bounds, exhausted budgets, unsupported context limits and cancellation do not dispatch extra inference requests.
- Wire fixtures prove lossless replay, retained signatures, correct incremental state and prefix stability.
- Dry-run lists every proposed size including 750k and 900k and explains any limit or unresolved capability; no credentials or full bodies appear in JSONL.

---

Everything above this line is the task specification. Everything below is the execution record.

# Execution

## Executor Notes
By: pi (claude-sonnet-4.6) @ 2026-12-05T14:25:00+01:00

- Added `--long-context` to `GeminiLatencyBenchmarks`, leaving plan074 streaming and plan081
  `--matrix` unchanged. Its default is a credential-free preflight/dry-run; `--self-test` runs the
  nine planned offline paths (three state modes × raw/chat/MAF); `--capability-check` performs only
  the model metadata GET and returns a verified input/output-limit manifest.
- Harness: versioned-seed synthetic corpus, varied code/document-like filler and exact
  early/middle/late facts; 4 chars/token local estimate plus `countTokens` calibration (one shape
  per target, max four attempts, ±5%); 1k–900k ladder plus optional 95%-of-usable safe boundary;
  exact correctness checks and no full prompt/signature/body logging.
- Three raw/abstraction paths: stateful Interactions (`previous_interaction_id`), stateless
  Interactions (`store:false`, exact original step/signature replay), and GenerateContent full
  history. Direct `IChatClient` and MAF use the same hooks as raw; the offline self-test proves all
  nine paths, state semantics and exact continuations.
- Every inference request records status, duration/headers, request/response bytes, request ID,
  thinking/summary/store settings, previous-interaction boolean, lossless-replay boolean for
  stateless turns, provider usage and finish status. Failed/canceled attempts are recorded as
  request observations. No automatic retry.
- Live hard gates: explicit model/credential, `--max-requests`, `--max-input-tokens`, `--usd-cap`,
  all uncached/cached/output price inputs, tier threshold and timeout. Preflight reserves the
  worst-case input/output exposure and USD estimate before the first inference; countTokens calls
  and optional DELETE cleanup are in the request/token bounds. `--cleanup-interactions` is an
  explicit owner-controlled policy, not the default.
- Capability evidence: `gemini-4-neon` metadata verified 1,048,576 input / 65,536 output and
  `countTokens`; safe boundary 991,769. Verified standard Developer API pricing: $3 input / $0.15
  cached / $15 output per 1M, no Neon context-size tier. Full and pilot manifests and source URLs
  are in `data/t01-preflight.md`, `data/t01-full-preflight.json`, `data/t01-pilot-preflight.json`.

## Executor Verification
By: pi (claude-sonnet-4.6) @ 2026-12-05T14:25:00+01:00

- `--long-context --self-test` — 9/9 fixture paths, exact answers, state/replay wire,
  unsupported-limit and live-cap exhaustion guards.
- Plan 081 regression: six-path synthetic matrix 18/18, 30 requests.
- `dotnet build -c Release` — 0 warnings/errors.
- `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests -c Release` — 259/259 passed.
- `bash scripts/verify-package.sh` — independent package install passed.
- Plan validator — 0 errors/warnings; `git diff --check` clean.
- T02 pilot preflight is bounded at 32 requests, 816,000 logical input-token exposure and
  **$2.02032** worst-case; recommended owner gate is 40 requests / 1M tokens / $5 / 180 s.
- Full three-block raw ladder preflight (including 991,769 boundary + count calls) is 360
  requests, 140,110,760 logical input-token exposure and **$380.787372** worst-case. It is not
  authorized and no live inference has been sent.


## Reviewer Verification

## Review Notes
