---
type: reference
description: "Plan 081 T01 - six-path live latency comparison, including stateless store:false control"
snapshot_date: 2026-12-05
---

# Six-path live latency comparison — Gemini 4 Neon

## Question and method

The extended Plan 081 asks whether GenerateContent is faster because of the API itself or because
of the package/MAF layers. It runs six paths:

1. Interactions raw HTTP
2. GenerateContent raw HTTP
3. Interactions direct `IChatClient` (manual tool loop)
4. GenerateContent direct `IChatClient` (manual tool loop)
5. Interactions `ChatClientAgent` (MAF tool loop)
6. GenerateContent `ChatClientAgent` (MAF tool loop)

The same `gemini-4-neon`, synthetic prompt/tools, explicit low thinking level, output cap, shared
`SocketsHttpHandler`, endpoint, and exact-answer/tool-operation checks are used at every layer.
Order rotates by sample. The raw and direct-chat paths use the same manual turn loop; the agent path
uses ordinary MAF invocation. Fresh sessions are used, and client/session construction is outside
the timed whole-task region. HTTP duration includes network, provider work and buffered response
transfer. Total-minus-HTTP is the measured host-layer residual, not a claim of pure adapter CPU
cost.

The first full matrix used Interactions' provider default: `store` omitted, so the server stores
the interaction and follow-up calls use `previous_interaction_id`; GenerateContent replays history.
The control matrix set Interactions `store:false`, replayed every original model step (including
signatures) and results, and never sent `previous_interaction_id`. GenerateContent was unchanged.
The request capture verifies `thinking_level`, summaries, max output, `store`, status and request
size on every request.

Successful full runs:

- state/default storage: 360/360 samples, 600 HTTP requests;
- `store:false`: 360/360 samples, 600 HTTP requests;
- raw text, summaries omitted with `store:false`: 40/40 samples, 40 HTTP requests.

Raw ignored JSONL is under `artifacts/benchmarks/`:

- `plan081-sixpath-live.jsonl`
- `plan081-sixpath-storefalse-live.jsonl`
- `plan081-sixpath-storefalse-summary-omit.jsonl`
- pilot/fixture-repair evidence: `plan081-sixpath-pilot.jsonl` and the
  `plan081-sixpath-storefalse-*-retest.jsonl` files.

Commands:

```text
GOOGLE_API_KEY=... GEMINI_INTERACTIONS_MODEL=gemini-4-neon dotnet run -c Release \
  --project benchmarks/GeminiLatencyBenchmarks -- --matrix --live --repeat 20 \
  --max-requests 1080 --thinking low --summaries auto --store default

GOOGLE_API_KEY=... GEMINI_INTERACTIONS_MODEL=gemini-4-neon dotnet run -c Release \
  --project benchmarks/GeminiLatencyBenchmarks -- --matrix --live --repeat 20 \
  --max-requests 1080 --thinking low --summaries auto --store false

GOOGLE_API_KEY=... GEMINI_INTERACTIONS_MODEL=gemini-4-neon dotnet run -c Release \
  --project benchmarks/GeminiLatencyBenchmarks -- --matrix --live --repeat 20 \
  --max-requests 40 --scenario text --thinking low --summaries omit --store false
```

## A. Provider-default storage: GenerateContent is faster

The pair is GenerateContent baseline vs Interactions candidate. Positive I-G means Interactions
was slower. Times are whole-task milliseconds; n=20 per pair.

| Scenario | Layer | Interactions median | GenerateContent median | I-G paired median | Interactions slower / GenerateContent slower | Sign p |
|---|---|---:|---:|---:|---:|---:|
| text | raw | 4,555 | 2,578 | +1,612 | 19 / 1 | 4.01e-5 |
| text | chat | 4,641 | 2,824 | +1,742 | 18 / 2 | 4.02e-4 |
| text | agent | 4,884 | 2,933 | +2,095 | 19 / 1 | 4.01e-5 |
| one tool | raw | 9,034 | 6,172 | +2,962 | 18 / 2 | 4.02e-4 |
| one tool | chat | 9,157 | 6,490 | +3,062 | 18 / 2 | 4.02e-4 |
| one tool | agent | 9,644 | 6,364 | +3,312 | 20 / 0 | 1.91e-6 |
| multi-tool | raw | 9,080 | 5,393 | +4,010 | 20 / 0 | 1.91e-6 |
| multi-tool | chat | 9,132 | 6,273 | +3,057 | 19 / 1 | 4.01e-5 |
| multi-tool | agent | 9,409 | 6,348 | +3,137 | 20 / 0 | 1.91e-6 |

This is present at **raw HTTP**, before either SDK/MEAI adapter or MAF. It is therefore not caused
solely by the package/client abstractions.

Measured host residuals (whole task minus sum of fully-buffered HTTP durations) were 0.2–0.9 ms
median across all 18 cells. Raw→chat and chat→agent paired differences varied by hundreds of ms
at the whole-task level, but split directions and were not stable across scenarios; provider/model
variance dominates those layer comparisons rather than local elapsed CPU time.

## B. `store:false` control: the endpoint gap collapses

| Scenario | Layer | Interactions median | GenerateContent median | I-G paired median | Interactions slower / GenerateContent slower | Sign p |
|---|---|---:|---:|---:|---:|---:|
| text | raw | 3,158 | 3,197 | −105 | 9 / 11 | 0.824 |
| text | chat | 2,745 | 2,553 | +65 | 10 / 10 | 1.000 |
| text | agent | 2,907 | 2,750 | +238 | 12 / 8 | 0.503 |
| one tool | raw | 6,092 | 5,742 | +362 | 13 / 7 | 0.263 |
| one tool | chat | 6,559 | 5,618 | −153 | 9 / 11 | 0.824 |
| one tool | agent | 6,118 | 5,811 | −88 | 9 / 11 | 0.824 |
| multi-tool | raw | 5,673 | 5,846 | −117 | 10 / 10 | 1.000 |
| multi-tool | chat | 6,128 | 6,145 | +132 | 11 / 9 | 0.824 |
| multi-tool | agent | 5,510 | 5,818 | +10 | 10 / 10 | 1.000 |

All nine paired API tests are statistically inconclusive, with medians between −153 ms and +362 ms
(except raw text −105, raw multi −117; agent text +238). The seconds-scale default-stateful gap is
gone when Interactions and GenerateContent are both stateless.

Reasoning medians were comparable, although not identical on every model window:

- text/tool/multi output-token medians remained equal or within one token;
- raw text reasoning under the stateless run was 37 (Interactions) vs 30.5 (GenerateContent), yet
  Interactions was still 105 ms faster in the paired median;
- raw tool and multi reasoning medians were 47 vs 48 and 85 vs 83.5 respectively;
- the sign direction did not track a systematic reasoning-token advantage.

## C. Summary omission check

With `store:false`, raw text and summaries omitted, both APIs were again effectively equal:
Interactions raw median 2,348 ms vs GenerateContent 2,370 ms; paired I-G median +106 ms, 11/9,
sign p=0.824. This run occurred in a separate time window from the `auto` run, so it is **not** a
paired estimate of the summary-setting cost (the Gemini 4 Neon raw API is highly variable by
minute). It does show that summary omission does not restore a hidden API gap: stateless raw calls
remain indistinguishable here.

## D. Interpretation

1. The package/MAF layers are not the source of the seconds-scale gap. Fully-buffered HTTP time
   is essentially the whole measured task (host residual sub-millisecond in medians).
2. The endpoint's default persistence mode is the main confound and measured effect. Interactions
   omitting `store` persisted state; GenerateContent was stateless. That costs about 1.6–4.0 s on
   these short synthetic workloads.
3. With `store:false` and full-history replay, the APIs are latency-equivalent within this n=20
   sample and variance. There is no evidence for a raw GenerateContent inference advantage in the
   stateless control.
4. This does **not** mean the provider defaults are interchangeable in product behavior. Stored
   Interactions can avoid client history upload on long contexts and enables server-side
   continuation; stateless mode requires caller replay and removes `previous_interaction_id`.
5. Parent decision: keep Interactions stateful where its session semantics are valuable; use
   explicit `Store=false` when single-turn/stateless latency is the comparison target or storage is
   not wanted. Do not switch transports based only on the original stateful-vs-stateless result.

## E. T02 action and compatibility note

The package keeps its stateful default (`store` omitted); changing it to false would change
`previous_interaction_id`, retention and replay semantics, and is not justified by a performance
benchmark alone. Hosts can already request explicit `Store=false` after weighing those semantics.

Thought summaries become opt-in as a separate, low-risk default cleanup: unset omits
`thinking_summaries`; explicit `true` sends `auto`; explicit `false` sends `none`. This preserves the
capability and removes an unnecessary output preference by default. The six-path benchmark drives
explicit values, so its matched-setting results remain the evidence for the transport question.

The accepted full-matrix cost basis is 1,240 HTTP requests (600 + 600 + 40) and 154,533
input, 13,157 output and 41,653 reasoning tokens. This excludes pilot and fixture-repair runs. The
API response does not expose a billed USD amount; exact charge must be read from the account
billing/usage console.
