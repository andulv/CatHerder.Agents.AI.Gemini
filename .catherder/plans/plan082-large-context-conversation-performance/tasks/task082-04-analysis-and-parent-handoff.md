---
type: task
description: "Task 082-04 - Analyze latency, cost and crossover; document policy options"
status: implemented
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T16:35:00+01:00
---
## Required Context

Read ../plan082-spec.md, ../plan082-implementation.md, Plan 081's evidence and benchmark source, project instructions and plan-task-standards. Follow the approved live budget gates.

## Objective

Produce a reviewable recommendation for CatHerder based on measured results and limitations.

## Scope

Evidence and recommendations only; no change to defaults, no parent modifications.

## Steps

1. Aggregate by model, actual logical input range, state mode, layer, workload and cache phase. Include attempted, correct, matched, failed and unsupported samples. Use per-block paired differences and equal-request-count comparisons; give medians, p10/p90, n, sign test or bootstrap intervals with stated method. Do not infer equality from a non-significant test. Flag small n and correlations from repeated continuations within one chain.
2. Plot context size versus initial/continuation/whole-chain time, request/response body bytes, cached input ratio, token exposure and estimated monetary cost. Show stateful-minus-stateless and Interactions-minus-GenerateContent differences with uncertainty. Report first request, continuation, warm-cache and tool-loop separately.
3. Estimate amortization across 1, 3, 10 and 30 continuations using measured setup/follow-up costs and stated assumptions. Do not extrapolate beyond supported sizes or infer future cache hits. Estimate a crossover interval only when replicated evidence supports it; otherwise state that none was established.
4. Reconcile estimated costs with isolated account billing where available; preserve model price snapshot, billing ambiguities, exact command, commit, machine, run timestamps, budgets, raw report paths, and cleanup status.
5. Write a concise parent handoff: supported limits, observed tradeoffs, retention/recovery implications, bandwidth and session replay requirements, suggested policy per context range with confidence, and specific defects/follow-ups if any. Link Plan 081 and Plan 078; update roadmap and issue. Leave code/default changes to a separate approved decision.

## Verification

- Every approved target has a clear outcome with n and evidence; missing/unrun cases and unverified model limits are not omitted.
- Report gives a defensible cost and latency comparison including >500k results where supported, or names the blocker and what is needed next.
- Plan/task validation, offline build/tests/package verification pass. Independent review accepts evidence before marking the plan completed.

---

Everything above this line is the task specification. Everything below is the execution record.

# Execution

## Executor Notes
By: pi (claude-sonnet-4.6) @ 2026-12-05T16:35:00+01:00

- Aggregated the 1k/50k/200k completed raw chains and the actual 500k/900k HTTP-429 outcomes.
  Report: `data/t04-analysis-and-parent-handoff.md`.
- Recomputed the completed-request cost from provider usage (uncached input $3/M, cached $0.15/M,
  output $15/M): about $7.18, materially lower than the conservative $26.34 reservation. The
  countTokens pricing/absence is called out rather than silently claimed billed or free.
- The recommendation keeps CatHerder's stateful Interactions default because of retention,
  recovery and tiny continuation-body semantics; stateless remains an explicit latency/retention
  tradeoff. No production default change is made.
- T03 remains blocked on owner budget and provider 429; no chat/agent/streaming inference claim is
  made. >500k endpoint acceptance is separated from complete matrix success and from unsupported
  context limits.
- Follow-ups are specific: capture Retry-After/error class, add request spacing (not automatic
  retry), and run a cheaper-model/authorized-quota stage if the owner wants the missing cells.

## Executor Verification
By: pi (claude-sonnet-4.6) @ 2026-12-05T16:35:00+01:00

- Report reconciles all 15 sample rows (9 successful chains, 6 incomplete 429 rows) and all
  countTokens records from the two ignored T02 raw reports.
- Every completed point has correctness, request count, bytes, latency, cache and cost context;
  500k/900k failures name the last status and request/turn number.
- No crossover recommendation is asserted; n=1 and the explicit T03 block are prominent.
- Offline gates and plan validator pass; T01's package/build/test gates remain green.

## Reviewer Verification

## Review Notes
