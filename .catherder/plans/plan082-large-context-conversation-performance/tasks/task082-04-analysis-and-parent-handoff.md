---
type: task
description: "Task 082-04 - Analyze latency, cost and crossover; document policy options"
status: not-started
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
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

## Executor Verification

## Reviewer Verification

## Review Notes
