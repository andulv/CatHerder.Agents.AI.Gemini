---
type: plan-implementation
description: "Plan 082 - implement and run the bounded long-context benchmark"
status: active
created: 2026-12-05T13:48:50+01:00
updated: 2026-12-05T13:48:50+01:00
---
# Plan 082 Implementation — Large-context conversation performance

## 0. Required Context

Read [plan082-spec.md](plan082-spec.md), the original prompt, Plan 081 evidence, the existing benchmark README/source and the project instructions. The owner requested an executable benchmark plan; execution and paid runs are separate dispatches. Do not start live inference without approved caps.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `not-started` | [Task P082-T01: Extend harness and verify limits, fixtures and budget gates](tasks/task082-01-harness-and-capability-gates.md) |
| `not-started` | [Task P082-T02: Run bounded raw HTTP size sweep and cache controls](tasks/task082-02-pilot-and-raw-size-sweep.md) |
| `not-started` | [Task P082-T03: Confirm large-context behavior with chat clients, MAF and tools](tasks/task082-03-agent-and-real-conversation-confirmation.md) |
| `not-started` | [Task P082-T04: Analyze latency, cost and crossover; document policy options](tasks/task082-04-analysis-and-parent-handoff.md) |

## 2. Task Parallelism

Sequential. T01 provides the harness and budget estimate. T02 establishes raw comparison and selects informative points. T03 confirms them at the chat/agent and streaming layers with separate caps. T04 analyzes and hands off. Offline harness work can proceed without credentials; no paid task may begin without an approved budget.

## 3. Acceptance Criteria

- [ ] Reproducible corpus and bounded harness, with verified model/endpoint limits and offline budget/replay tests.
- [ ] Three-arm comparison across the approved size ladder, explicitly including 500k, 750k, 900k and the maximum safe supported distinct point, with unsupported or budget-blocked cells explained.
- [ ] Initial load, genuine multi-turn history, first/later continuations, cache observations, selected tool loops, chat/MAF overhead and separate streaming subset measured or explicitly blocked.
- [ ] Per-request and whole-chain results include effective logical context, provider usage, request/response bytes, latency, correctness and cost; record all setup/cleanup attempts and caps.
- [ ] Sanitized report gives paired distributions, cost assumptions, limitations and a justified state-policy recommendation without changing defaults.
- [ ] Offline tests, build, package gate and plan validator pass. Independent review accepts results before completion.
