---
type: reference
description: "Plan 082 T02 - raw pilot and bounded large-context capability sweep"
snapshot_date: 2026-12-05
---

# Plan 082 T02 — Pilot and raw size sweep

## Commands and caps

Approved by the owner for the first T02 stage:

- model: `gemini-4-neon`;
- raw HTTP, three arms: Interactions stateful, Interactions `store:false`, GenerateContent;
- sizes: 1k and 50k for the first pilot, one block, one setup + three continuations;
- then a separate incremental ladder at 200k, 500k and 900k;
- `ReasoningEffort.Low` equivalent, summaries none, output cap 512;
- hard caps: $65, 90 requests, 30M logical input-token exposure, 300s/request;
- no retries; countTokens calibration; no explicit cleanup (retention reported).

Raw JSONL (ignored): `artifacts/benchmarks/plan082-pilot.jsonl` and
`artifacts/benchmarks/plan082-size-sweep.jsonl`.

## A. 1k / 50k pilot — 6/6 correct

One block, three arms. `countTokens` calibrated the corpus to 972 tokens at the 1k target and
51,896 at 50k. All exact early/middle/recent continuation checks passed.

| Target | Arm | Whole chain | HTTP calls | Request bytes | Initial / later HTTP ms | Cached input |
|---|---|---:|---:|---:|---:|---|
| 1k | stateful | 19.27 s | 4,930 | 3,686 / 4,641 / 4,718 / 6,227 | 0 on short cold chain |
| 1k | stateless | 14.34 s | 20,694 | 3,063 / 3,406 / 3,850 / 4,004 | 0 |
| 1k | GenerateContent | 13.41 s | 19,909 | 3,166 / 3,071 / 3,174 / 3,993 | not reported at this size |
| 50k | stateful | 20.68 s | 201,690 | 4,864 / 4,634 / 5,196 / 5,986 | 49,874–50,013 on continuations |
| 50k | stateless | 15.95 s | 808,413 | 6,286 / 2,107 / 4,026 / 3,526 | 49,874–50,073 on continuations |
| 50k | GenerateContent | 14.54 s | 807,202 | 4,003 / 2,810 / 3,699 / 4,017 | 49,874–50,036 on continuations |

Findings:

- Stateful Interactions' continuation payloads were tiny (~274 bytes): the server state reference
  is doing what it is intended to do.
- Stateless Interactions and GenerateContent replayed ~202k bytes per 50k continuation on the
  model wire, about four times the bytes at this synthetic tokenization ratio.
- At 50k, all arms showed 95–96% cached input on later turns. Stateful transmission reduction did
  not remove the total model-input/cached context; the provider still reported ~52k input.
- The provider-default stateful initial request is visibly slower here, and that persisted in the
  whole chain. No 1k/50k result establishes a crossover.

Pilot accounting: 27 HTTP requests including countTokens, 517,143 reserved input tokens,
$1.58142 worst-case uncached estimate.

## B. 200k — 3/3 correct

`countTokens`: 199,566 logical input after calibration (initial attempt 212,131, second 199,566).

| Arm | Whole chain | Request bytes | Initial / later HTTP ms | Continuation cache |
|---|---:|---:|---:|---:|
| stateful Interactions | 49.75 s | 760,598 | 34,755 / 4,111 / 6,231 / 4,651 | 197,842–198,022 (~99%) |
| stateless Interactions | 26.81 s | 3,043,040 | 6,434 / 4,166 / 2,490 / 13,697 | 197,544–197,689 (~99%) |
| GenerateContent | 19.63 s | 3,042,928 | 7,253 / 3,491 / 3,616 / 5,252 | 197,838–198,002 (~99%) |

The 200k stateful first turn was 34.75 s, 5.4× the stateless raw first turn and 4.8× the
GenerateContent first turn. Later stateful requests still use 271–274-byte bodies, but their
provider input count remains ~200k and they are cached. The lower transmission is real; “less
model work” is not.

All three were correct. This is one block, not a statistical crossover result.

## C. 500k / 900k — provider 429 quota/rate blocking, not correctness failure

`countTokens` calibration succeeded:

- 500k target: 540,803 first attempt, **498,798** calibrated.
- 900k target: 982,595 first attempt, **898,714** calibrated.

Inference then hit HTTP 429:

| Target | Arm | Result before 429 | Classification |
|---|---|---|---|
| 500k | stateless Interactions | 2/4 requests succeeded; third 429 | blocked |
| 500k | GenerateContent | first request 429 | blocked |
| 500k | stateful Interactions | first request 429 | blocked |
| 900k | stateless Interactions | first request 429 | blocked |
| 900k | GenerateContent | 2/4 succeeded; third 429 | blocked |
| 900k | stateful Interactions | first request 429 | blocked |

The recorded requests verify:

- no model capability/context-limit 400 was observed;
- the successfully sent large requests used the intended logical context (498,833 or 899,123
  provider input tokens);
- later continuations remained cached where they completed (496,776 for 500k stateless;
  897,066 for 900k GenerateContent);
- the run stopped on 429 and performed no retry.

The 429 response body/Retry-After was intentionally not persisted by the benchmark's no-body policy;
therefore the safe classification is **provider quota/rate-limit blocker**, not “unsupported context.”
A separately approved 429-inspection pilot with longer spacing, a lower model tier or a quota
increase is required to distinguish TPM/RPM from model/service capacity. This plan does not treat
these as fast or failed-semantic samples.

## D. Accounting

Incremental 200k/500k/900k stage:

- 28 HTTP attempts (count + inference failures/successes), below the 90-request cap;
- 11,268,869 reserved input-token exposure, below the 30M cap;
- $24.753969 conservative uncached estimate, below the $65 cap;
- execution stopped normally on the recorded 429s, not on local timeout/caps.

Combined with the approved 1k/50k pilot: 55 accounted HTTP requests and roughly $26.335389
conservative exposure, still below the two-stage approved ceilings.

## E. T02 outcome

- 1k, 50k and 200k are valid measured size points with exact correctness and cache/byte evidence.
- 500k and 900k are **capability partly demonstrated but completion blocked by provider 429**;
  the model can accept these contexts (successful requests occurred), but the one-block 3-arm
  continuation matrix cannot complete at the current quota/time spacing.
- Stateful state is not free: it cuts transmitted continuation bytes dramatically, but the first
  stored interaction and its provider-side setup were the slowest at every fully completed point.
- No crossover was established. The evidence instead supports two workload policies pending T03:
  use stateful mode for long-session retention/recovery and bandwidth, but expect short-run setup
  and storage overhead; use stateless/GenerateContent for short chains, where replay is cached and
  the storage penalty is absent.
