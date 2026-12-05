---
type: reference
description: "Plan 082 T01 - capability, pricing and staged live-budget preflight"
snapshot_date: 2026-12-05
---

# Plan 082 T01 preflight

## Verified model capability

Non-inference `GET /v1beta/models/gemini-4-neon` using the host's `CatHerder.Web` user secret:

- model: `models/gemini-4-neon`
- input token limit: **1,048,576**
- output token limit: **65,536**
- supported methods: `generateContent`, `countTokens`, `batchGenerateContent`
- captured at: 2026-12-05T13:17:37.8383572+00:00

The separate Interactions path was already accepted live by Plan 081 on this model. Model metadata
does not publish endpoint-specific Interactions limits separately; the plan's live capability run
will mark any endpoint rejection instead of assuming parity.

With 4,096 input headroom and 512 output tokens, the 95%-of-usable boundary is **991,769** logical
input tokens. The fixed ladder (1k, 10k, 50k, 100k, 200k, 500k, 750k, 900k) and this boundary are all
below the verified model input limit.

## Verified pricing snapshot

Gemini Developer API / AI Studio, standard paid tier, 2026-12-05:

| Rate | USD / 1M tokens |
|---|---:|
| input | $3.00 |
| implicit context-cached input | $0.15 |
| output, including thinking tokens | $15.00 |

No input-size threshold was published for `gemini-4-neon` on the Developer API pricing page; the
conservative preflight uses the flat uncached $3.00 input rate everywhere. Count-token calls are
included in request and token-exposure caps, but not in this monetary estimate because the API
pricing contract does not list an additional countTokens charge. Explicit cache resources and
grounding are not used.

Sources captured from official Google documentation:

- https://ai.google.dev/gemini-api/docs/pricing#gemini-4-neon
- https://blog.google/innovation-and-ai/models-and-research/gemini-models/introducing-gemini-4-neon/
- https://ai.google.dev/gemini-api/docs/models/gemini-4-neon

The exact billed USD amount still requires the account's usage console; the benchmark records the
fully reproducible token basis.

## Offline harness gates

`GeminiLatencyBenchmarks --long-context --self-test` passes all nine synthetic paths:

- Interactions stateful / raw, direct chat, MAF agent;
- Interactions stateless full-step/signature replay / raw, direct chat, MAF agent;
- GenerateContent full-history replay / raw, direct chat, MAF agent.

It also verifies deterministic/versioned corpus facts, seed separation, exact answers, stateful
`previous_interaction_id`, stateless `store:false`, stateless signature replay, budget rejection,
option rejection and unsupported-limit reporting. The CI workflow runs the self-test by default.

## T02 pilot gate (requested first live stage)

Exact pilot: 1k and 50k, raw layer only, all three modes, one block, three continuations, one shared
calibration per size (`countTokens`).

Preflight (`data/t01-pilot-preflight.json`):

- 24 inference HTTP requests;
- 8 worst-case countTokens calls;
- **32 requests** total;
- **816,000** logical input-token exposure;
- 12,288 output-token exposure;
- worst-case uncached estimate: **$2.02032**.

Recommended hard pilot caps:

- `--max-requests 40`
- `--max-input-tokens 1000000`
- `--usd-cap 5`
- `--timeout-seconds 180`
- the verified pricing rates above.

Command after owner approval:

```text
GOOGLE_API_KEY=... GEMINI_INTERACTIONS_MODEL=gemini-4-neon \
dotnet run --project benchmarks/GeminiLatencyBenchmarks -c Release -- \
  --long-context --live --model gemini-4-neon \
  --sizes 1k,50k --blocks 1 --continuations 3 \
  --arms all --layers raw --seed 8201 --count-tokens \
  --input-price-per-million 3 --cached-price-per-million 0.15 \
  --output-price-per-million 15 --pricing-tier-tokens 10000000 \
  --max-requests 40 --max-input-tokens 1000000 --usd-cap 5 \
  --timeout-seconds 180 \
  --out artifacts/benchmarks/plan082-pilot.jsonl
```

Do not expand to the 100k–991,769k ladder from this evidence; the task requires a separate
inspection and owner-approved cap after the pilot.

## Full ladder estimate (not authorized)

Three raw arms, three blocks, setup + three continuations, all fixed sizes plus the 991,769-token
boundary, with `countTokens` calibration (`data/t01-full-preflight.json`):

- 324 inference requests (the eight-size ladder alone is 288);
- 36 countTokens requests;
- **360 requests** total;
- **140,110,760** logical input-token exposure;
- 165,888 output-token exposure;
- worst-case uncached estimate: **$380.787372**.

This is the upper bound to discuss after T02's pilot and capability findings. The current plan
status intentionally leaves it blocked pending the owner's explicit USD/request/token caps.
