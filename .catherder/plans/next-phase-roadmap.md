# Provider improvement roadmap — Plans 071–082

Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e). Planning only. Existing Plans 058, 065–068 and 070 remain implemented pending collective review. Plan 071 is implemented and verified: 169 offline tests, clean build and independent package install, 11 live tests skipped. See issue #7. Plans 072 and 073 are implemented and verified (207 offline tests). Plan 074 implemented (210 offline tests; 18 synthetic benchmark samples passed). Plan 075 implemented (216 offline tests). Plan 076 implemented (230 offline tests). Plan 077 implemented (257 offline tests; clean build, synthetic benchmark and independent package install passed). All critical/high-priority plans 071–077 are implemented. Plan 081's six-path raw/chat/agent matrix is implemented: the default Interactions storage mode was 1.6–4.0 s slower at raw HTTP, while `store:false` made the APIs statistically indistinguishable across n=20 cells; summaries are now opt-in, with the stateful default retained for its continuation semantics. Plans 078–080 remain pending implementation. Independent review remains outstanding.

| Plan | Priority | Dependencies | Issue |
|---|---|---|---|
| [71 — Streaming correctness and content ordering](plan071-streaming-correctness-content-order/plan071-spec.md) | Critical | None. Establish this as the first implementation baseline. | [#7](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/7) |
| [72 — Stateful and stateless execution with lossless replay](plan072-stateful-stateless-replay/plan072-spec.md) | High | 071 first; coordinate option and metadata contracts with 073. | [#8](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/8) |
| [73 — MEAI alignment, middleware and provider options](plan073-meai-alignment-provider-options/plan073-spec.md) | High | 071 baseline; coordinate public state policy with 072. T01/T02 may start before 072 implementation. | [#9](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/9) |
| [74 — Streaming progress and latency benchmarks](plan074-streaming-progress-latency-benchmarks/plan074-spec.md) | High | 071 for reliable events; baseline measurements can start immediately. Coordinate 073 telemetry. | [#10](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/10) |
| [75 — Citations, annotations and complete usage metadata](plan075-citations-usage-metadata/plan075-spec.md) | High | 071 ordered content; coordinate durable metadata with 072/073. | [#11](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/11) |
| [76 — Hosted-file integration and multimodal input](plan076-hosted-file-multimodal-input/plan076-spec.md) | High | 070 already implemented; 071 and 073 for mapping/options; coordinate replay with 072. | [#12](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/12) |
| [77 — Interaction lifecycle, cancellation and resumption](plan077-interaction-lifecycle-resumption/plan077-spec.md) | High | 072 state policy, 073 option/error contract and 071 reducer. | [#13](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/13) |
| [78 — Context caching, service tiers and transport optimization](plan078-caching-service-tier-transport/plan078-spec.md) | Medium | 074 baseline and 073 options/transport contract; coordinate 072 state policy and 076 file references. | [#14](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/14) |
| [79 — Multimodal generation: images, audio and video](plan079-multimodal-generation/plan079-spec.md) | Medium | 071 ordered mapping, 073 options, 076 input contract, 077 for any asynchronous generation. | [#15](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/15) |
| [80 — Additional hosted tools and authentication](plan080-additional-hosted-tools-authentication/plan080-spec.md) | Low–medium | 073 configuration/auth boundary, 075 annotations, 076 hosted files and 077 lifecycle where applicable. | [#16](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/16) |
| [81 — Live transport latency: Interactions vs GenerateContent](plan081-live-transport-latency/plan081-spec.md) | Medium | 074 harness (implemented) and 073 option mapping. Closes 074's "no live benchmark" gap with a controlled comparison; acts on the result. | [#20](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/20) |

| [82 — Large-context conversation performance](plan082-large-context-conversation-performance/plan082-spec.md) | High (measurement) | 081 baseline, 072 lossless replay, 074 streaming metrics; informs 078 and parent state policy. | [#21](https://github.com/andulv/CatHerder.Agents.AI.Gemini/issues/21) |

## Execution order

1. Plan 071 correctness. Start 074 baseline measurement in parallel if practical.
2. Plan 073 contract/option work and Plan 072 replay/state policy; agree shared contract before implementation. Finish 073 integration and 074 progress instrumentation.
3. Plans 075 and 076 attribution and reusable media; coordinate shared content changes.
4. Plan 077 lifecycle and recovery, then 078 measured performance changes.
5. Plans 079 and 080 capability-gated features; no speculative APIs. Plan 081 when the parent's transport question needs an answer; one bounded live run per task. Remote MCP, Computer Use and managed agents require a separate approved scope.

6. Plan 082: T01 harness/preflight and T02 raw 1k/50k/200k comparison are implemented; 500k/900k inference was quota-blocked (HTTP 429), and the owner stopped paid T03 chat/agent/streaming execution. T04 evidence is handed off; the plan remains active/blocked, with no default change.

Preserve Interactions as default. Use official adapters as supplemental. Verify actual API/model support, not just docs or mock tests. Live tests require credentials and a bounded budget; parent integration and publication remain separate review gates.
