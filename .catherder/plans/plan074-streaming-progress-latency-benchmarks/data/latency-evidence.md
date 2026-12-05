# Offline latency evidence and host handoff

CI run [47182707347](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47182707347), code `08006c8`: 210/210 unit tests passed; 0 build warnings/errors; 12 credential-gated live tests skipped; 18 synthetic benchmark samples passed; independent package install passed. No live requests.

Run `dotnet run --project benchmarks/GeminiLatencyBenchmarks -- --help` for options. The CI run artifact contains JSONL samples and summaries. Fixture: 15 ms header delay, 12 ms per frame, 17-byte reads, three repetitions. Times below are median (min–max) milliseconds.

| Scenario | Interactions | GenerateContent |
|---|---:|---:|
| Text | 126.4 (125.6–185.4) | 53.5 (53.1–295.8) |
| Tool loop | 227.8 (226.7–254.1) | 119.5 (117.8–123.8) |
| Media | 125.7 (125.5–128.2) | 54.7 (53.6–60.3) |

The transports receive different event counts and shapes. These results establish fixture baselines, not model or production throughput comparisons. Startup and allocations vary.

## Live Plan 081 six-path follow-up

The live extension runs raw HTTP, direct `IChatClient`, and MAF `ChatClientAgent` paths for both
APIs. With Interactions' default storage, GenerateContent was seconds faster at every layer. With
explicit Interactions `store:false` (full-history replay), the raw/chat/agent API differences
collapsed to roughly −0.15 to +0.36 s paired median and all sign tests were non-significant at
n=20. The measured host-layer residual was sub-millisecond in medians. See the exact requests,
method, token counts and distributions in the
[six-path live comparison](../../plan081-live-transport-latency/data/six-path-live-comparison-2026-12-05.md).

## Host handoff

Use a bounded Channel<GeminiInteractionProgress> with AllowSynchronousContinuations=false and a drop policy. Drain it concurrently with streaming. Match progress events by RequestId; do not buffer visible text while waiting for a terminal event. Events are transient, optional, and may be lost. The host owns cancellation and channel completion. A complete FunctionCallContent from the actual stream, not a progress event, is the input to any invocation decision.

Do not run incomplete calls. Only overlap a complete call with model output if the host explicitly authorizes it, the call is safe/read-only and independent, and the host can cancel it. Do not submit results to the model before the terminal response. Never repeat a side effect on retry. Reject conflicting IDs and do not infer success from progress events. Use normal MEAI/MAF invocation by default.

Synthetic schedule (virtual clock; no live tool invocation): model terminal at 150 ms; two independent read-only calls complete their argument streams at 50 and 100 ms; tool durations 100 and 70 ms. Starting both after terminal finishes at max(150+100,150+70)=250 ms; authorized overlap finishes at max(150,50+100,100+70)=170 ms, a theoretical 80 ms reduction. Change these inputs to reproduce the calculation. This is a deterministic scheduling model, not a measured production speedup. No parent code or provider tool execution was changed.
