---
type: reference
description: "Plan 082 T04 - evidence-only analysis and parent handoff after owner stopped paid execution"
snapshot_date: 2026-12-05
---

# Plan 082 — Analysis and CatHerder handoff

## Decision-quality summary

Plan 082 has useful raw-API evidence through 200k, plus successful partial large requests at 500k
and 900k. It does **not** have completed >500k three-mode chains, chat/MAF confirmation or a
streaming subset because the owner stopped paid execution after T02 and the 500k/900k calls were
provider-HTTP-429 blocked.

Confidence by conclusion:

- **High**: the harness, state modes, replay and request-shape controls work; 1k/50k/200k exact
  retrieval succeeded in all three raw modes (9/9 chains).
- **Medium**: stateful Interactions has a visible setup/storage latency penalty on these short
  chains and dramatically smaller continuation request bodies; only n=1 per mode/size beyond the
  1k/50k pilot, so this is screening evidence, not an estimated population distribution.
- **High**: provider token accounting still includes the whole logical context. Stateful smaller
  request bytes do not mean lower token input or lower model cost after caching.
- **High**: 500k/900k are accepted by the endpoint in principle (countTokens succeeded; at least
  one 500k and two 900k inference requests succeeded), but the complete matrix is **quota/rate
  limited** in the current account/time window.
- **Not established**: a performance crossover; >500k completed stateful/stateless/GenerateContent
  chains; large-context direct-client/MAF overhead; first-visible-text streaming behavior.

## 1. Measured raw results

Fully completed exact-retrieval chains:

| Target | Stateful whole / bytes | Stateless whole / bytes | GenerateContent whole / bytes |
|---:|---:|---:|---:|
| 1k | 19.27 s / 4,930 | 14.34 s / 20,694 | 13.41 s / 19,909 |
| 50k | 20.68 s / 201,690 | 15.95 s / 808,413 | 14.54 s / 807,202 |
| 200k | 49.75 s / 760,598 | 26.81 s / 3,043,040 | 19.63 s / 3,042,928 |

Observed continuation body sizes at 50k/200k explain the bandwidth difference:

- stateful continuation: ~271–275 bytes, using `previous_interaction_id`;
- stateless Interactions and GenerateContent: ~202–203k or ~760–762k bytes at 50k/200k, because
  the complete history is replayed;
- the model still reported ~52k or ~200k input on every stateful continuation.

Cache behavior at 50k and 200k was essentially identical across arms:

- 50k later turns: 95.8–96.0% cached input;
- 200k later turns: 98.9% cached input.

Thus, stateful continuation's network saving is real while its model/cache accounting is equivalent;
it does not create a free small context for billing. The observed higher whole-chain latency is
therefore compatible with server-side persistence/setup/retention work, not with client upload,
because the expensive gap is present before/during the first stateful stored interaction and is
not explained by 270-byte follow-ups.

## 2. The large-size blocker

`countTokens` verified calibrated sizes:

- 500k target: 540,803 first shape → 498,798 calibrated;
- 900k target: 982,595 first shape → 898,714 calibrated.

Inference outcomes:

- 500k stateless: first two turns completed, third returned 429;
- 500k GenerateContent: first request 429;
- 500k stateful: first request 429;
- 900k stateless: first request 429;
- 900k GenerateContent: first two turns completed, third 429;
- 900k stateful: first request 429.

Successful large requests prove endpoint acceptance for context of that magnitude; the 429s do
not prove unsupported size. The benchmark intentionally did not retry. To continue, the run needs
pacing/quota separation, a higher account quota, or an authorized lower-rate model; any of those
changes is a new controlled stage and must remain separate from these samples.

## 3. Cost and exposure

Across the completed and partially completed raw runs:

- 1k/50k/200k chains: 9/9 correct;
- 500k/900k: 6/6 chains incomplete because of 429; four successful large inference turns before
  those failures prove acceptance but not completion;
- 5,833,298 successful-request input tokens;
- 3,623,968 cached input tokens (62.1% aggregate; small 1k cold chains dilute the value);
- 234 output tokens;
- 1,689 reasoning tokens;
- cost using the verified rates and provider usage: approximately **$7.18** for the successful
  requests, excluding any account side charge for countTokens and excluding requests rejected by
  429.

The chain-level cached estimates for completed points were equal across state modes because the
provider input/cached counts were equal: at 50k about $0.198 per chain and at 200k about
$0.707–0.708 per completed chain. Stateful's byte saving is an egress/bandwidth/session benefit,
not a direct token-cost saving in this data.

## 4. What CatHerder should do now

### Recommended default

Keep the existing stateful Interactions default for CatHerder sessions. It has:

- tiny continuation bodies;
- durable `previous_interaction_id` semantics;
- recovery/retention behavior that stateless replay does not provide;
- explicit lossless replay already implemented when a host chooses `Store=false`.

Do not switch the parent to GenerateContent from Plan 082. That would trade short-run latency for
state/lifecycle/citation semantics and would ignore the 200k evidence's identical provider usage
and cache accounting.

### When `Store=false` is useful

Offer/retain it as an explicit policy for:

- short, stateless invocations;
- callers that do not want server-side retention;
- one-shot long-context jobs where full replay is acceptable and request-body size is not a
  constraint;
- hosts that already persist and authorize the complete message/step/signature history.

At 50k/200k, it avoids the measured stateful storage/setup latency, but it uploads hundreds of
kilobytes to megabytes on every continuation. Use it deliberately, not globally.

### Missing evidence required before a stronger policy

1. A longer-spaced / higher-quota 500k and 900k rerun, without retries inside the same sample.
   Capture `Retry-After`, provider error code and quota family without persisting body secrets.
2. Direct `IChatClient` + MAF confirmation at 50k and 200k. Plan 081 showed sub-millisecond local
   residual on short raw/chat/agent paths, but that is not proof at megabyte replay sizes.
3. A separate streaming measurement at modest and one >500k point.
4. A cheaper pinned model if the goal is more repetitions; do not substitute it into this Neon
   series without labeling it as a new series.

## 5. Follow-up defects / improvements

- Add `RetryAfter` and a sanitized provider error code to the long-context request observation.
  The 429 blocker currently has status but not the actionable quota reason/header.
- Add a live option for a request-spacing gate or repeated-run cap; do not add automatic retry.
- Consider a plan-scoped “large-context smoke” using a cheap 1M model after verifying Interactions
  support, while keeping the Neon series separate.
- Do not turn the local 4-char/token estimator into a policy; actual `countTokens` calibration is
  the only measured input control.

## 6. Acceptance state

T01 is implemented. T02 is implemented with complete evidence plus explicit 500k/900k quota
blockers. T03 is owner-blocked and no paid chat/agent/streaming samples were run. T04's evidence
and recommendation are implemented. The plan remains active/blocked, not “completed,” because its
live acceptance criteria intentionally require a T03 point above 500k and independent review.
