# Gemini latency benchmarks

The original command runs the Plan 074 streaming benchmark. Use `--matrix`
for Plan 081's non-streaming six-path comparison.

Offline fixture (no API calls):

```sh
dotnet run --project benchmarks/GeminiLatencyBenchmarks -c Release -- --matrix --repeat 2
```

Live pilot (requires GOOGLE_API_KEY and GEMINI_INTERACTIONS_MODEL in the environment):

```sh
mkdir -p artifacts/benchmarks
dotnet run --project benchmarks/GeminiLatencyBenchmarks -c Release -- --matrix --live --repeat 2 --max-requests 120 > artifacts/benchmarks/matrix-pilot.jsonl
```

Full matrix after pilot review and budget approval:

```sh
dotnet run --project benchmarks/GeminiLatencyBenchmarks -c Release -- --matrix --live --repeat 20 --max-requests 1080 --store default > artifacts/benchmarks/matrix-live-default.jsonl
dotnet run --project benchmarks/GeminiLatencyBenchmarks -c Release -- --matrix --live --repeat 20 --max-requests 1080 --store false > artifacts/benchmarks/matrix-live-stateless.jsonl
```

Use `--scenario text|tool|multi` to limit a run, and `--thinking low|medium|high`.
Use `--store default|false`: `default` omits the Interactions field and exercises the
provider's stateful continuation behavior; `false` forces stateless Interactions and requires
full history replay. The latter is the endpoint-parity control — it removes server-side storage
from the comparison but intentionally loses `previous_interaction_id`.
Use `--summaries auto|none` for explicit summary controls; `--summaries omit`
runs only the raw paths because the current Interactions adapter always emits
a summary setting. Compare repeated raw text runs with auto, none, and omit;
do not interpret separate time windows as interleaved pairs.

## Method

For each scenario, rotate the six cells within each repetition and reverse
blocks of six. Use one connection pool and fresh agents/sessions. Exclude
client and session construction. Time the whole task and each HTTP request
through buffered response completion. Raw and chat paths use a bounded manual
tool loop; agent uses ordinary MAF invocation. Each tool returns a constant.
Check the exact final answer and tool name multiset. Four requests maximum per
sample; a global hard request cap includes failed attempts. The full matrix
requires at least 600 requests and at most 1080. The cap is not a monetary
limit. Use a compatible low-cost model and agree a monetary limit separately.

Record status, request ID, actual thinking fields, bytes and provider usage
for each HTTP request. Do not log prompts, results, thought signatures or
credentials. A missing token count is unknown. Report medians and linearly
interpolated p10/p90 for correct, matched-setting samples; do not mix failures
with successful latency. Pair by scenario and repetition and equal request
counts. Sign test excludes ties; two-sided exact binomial probability.
HTTP time includes network, provider inference and response transfer; total
minus HTTP time is a host-side residual (including tool dispatch and logging
instrumentation), not pure adapter CPU time. Differences in wire layout,
tool schema serialization and provider state management can change inference
cost. Do not attribute live differences solely to host code.

Fixture timing is a harness smoke test, not provider performance evidence.
Record the model ID, actual settings, commit, machine, date, cost and raw
report path before drawing conclusions. The first pilot must validate SDK
thinking option mapping and tool round trips; incompatible settings are
reported as unmatched and are not included in comparable latency summaries.

## Large-context conversation benchmark (Plan 082)

Run `--long-context --help`. The default is an offline preflight; `--self-test`
runs the nine-mode fixture (stateful/stateless Interactions and GenerateContent
at raw/chat/MAF) plus corpus and budget guards. Live mode refuses to start
unless model, credentials, `--max-requests`, `--max-input-tokens`, `--usd-cap`,
pricing rates and `--timeout-seconds` are explicit. Use `--capability-check`
for the non-inference model metadata GET.

The three primary arms are:

- Interactions with provider-default storage and `previous_interaction_id`;
- Interactions with `store:false` and lossless full-step/signature replay;
- GenerateContent with full content-history replay.

The context target list is 1k, 10k, 50k, 100k, 200k, 500k, 750k and 900k;
`--add-boundary` adds the 95%-of-usable model-limit point when metadata is
verified. Raw JSONL never includes prompt bodies, signatures or credentials.
