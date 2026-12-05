---
type: plan-implementation
description: "Plan 081 - execute the live Interactions vs GenerateContent latency comparison and close the gap if it is ours"
status: active
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-05T04:20:00+01:00
---
# Plan 081 Implementation — Live transport latency

## 0. Required Context

Read [plan081-spec.md](plan081-spec.md), the prompt, the
[evidence](data/live-latency-evidence.md) and project instructions. Plan 074's
`benchmarks/GeminiLatencyBenchmarks` is the harness to extend, not replace. Live runs need the
owner's go-ahead and a budget per task (spec §4); record the exact commands.

## 1. Tasks

Allowed task statuses: not-started, in-progress, blocked, implemented, reviewed, completed.

| Status | Task |
|---|---|
| `implemented` | [Task P081-T01: Live alternating comparison and thinking-cost measurement](tasks/task081-01-live-comparison.md) |
| `not-started` | [Task P081-T02: Act on the result: remove, opt-in, or record](tasks/task081-02-act-on-result.md) |

## 2. Task Parallelism

Sequential. T02 depends on T01's numbers and on the owner's disposition of them.

## 3. Acceptance Criteria

- [ ] Six-path matrix (raw HTTP, direct chat, MAF agent × both APIs) on the same workloads, including complete tool loops and per-HTTP timings, for both provider-default Interactions storage and explicit `store:false`.

- [ ] A live comparison with stated n, interleaved adapters, identical thinking level on both
      sides, distributions and paired differences recorded as JSONL (ignored) and a committed
      sanitized summary.
- [ ] Reasoning-token counts per sample show whether the two APIs thought alike on the same prompt.
- [ ] `thinking_summaries: "auto"` measured present vs absent at the same thinking level.
- [ ] One of the three outcomes in spec §3 recorded, with the evidence that supports it.
- [ ] If the gap was ours: the change is made (default removed or opt-in), covered by a unit test
      on the request shape, and the public-API/compatibility note is written.
- [ ] Plan 074's evidence file links the live table.
- [ ] Offline build, unit tests and the package gate pass; live runs recorded with commit, CI run
      and cost.
- [ ] Independent review accepts the work before completion.
