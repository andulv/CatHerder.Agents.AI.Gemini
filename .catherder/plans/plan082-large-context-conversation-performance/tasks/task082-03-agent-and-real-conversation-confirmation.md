---
type: task
description: "Task 082-03 - Confirm large-context behavior with chat clients, MAF and tools"
status: not-started
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
---
## Required Context

Read ../plan082-spec.md, ../plan082-implementation.md, Plan 081's evidence and benchmark source, project instructions and plan-task-standards. Follow the approved live budget gates.

## Objective

Determine whether adapter or agent behavior changes the result for large, real multi-turn histories.

## Scope

Selected points only, using all three modes at raw/chat/agent levels; separate limited streaming subset. No production changes.

## Steps

1. Choose 50k, 200k, 500k, and at least one supported point above 500k (prefer 750k or 900k), plus any crossover point. Omit redundant points only with an explicit reason. Obtain a new bounded budget estimate. Use a staged 1–3 block pilot and expand only where evidence warrants it.
2. For selected points compare one large initial message with a genuine multi-turn history of the same logical size (for example 8 and 32 setup turns at one high-value point; record setup calls/cost and actual history length). Preserve original model outputs, signatures and tool records for each arm. At comparable logical context, issue a deterministic two-tool task whose exact answer combines an early-history fact with a tool result, and validate exact tool names/arguments/results and final output. Count per-turn changes in context size. Avoid repeated expensive full-grid setup by selecting the smallest informative subset.
3. Execute identical semantic workloads through raw HTTP, direct IChatClient with a manual tool loop and MAF ChatClientAgent with automatic tools. Compare per-request and whole-task times, residuals, bytes, allocation/peak memory where instrumented, usage, correctness and persisted-session round trip. Match number of model requests for paired overhead comparisons; report different turn counts separately.
4. At one modest and one supported >500k point, run a separate streaming subset through the three modes using the existing streaming instrumentation. Measure time to headers, first visible text, first complete tool call, total and final correctness. Do not combine with non-streaming results. Skip only with a recorded capability or approved-budget constraint.
5. Increase repetitions to 10–20 independent blocks at the measured crossover or largest uncertain decision-relevant point if cost permits. Use same-block pairs and keep tool/streaming results separate.

## Verification

- Both chat clients and both Interactions state modes complete the chosen MAF tool scenario correctly, or report precise capability/adapter failure.
- At least one measured chat/agent point exceeds 500k if a common supported model and approved budget permit; never treat a shorter actual context as evidence at that point.
- Report initial/continued and many-turn vs bulk-context results separately, with actual effective input and tool-loop counts.
- All offline regression, package and fixture gates pass; no change to production defaults.

---

Everything above this line is the task specification. Everything below is the execution record.

# Execution

## Executor Notes

## Executor Verification

## Reviewer Verification

## Review Notes
