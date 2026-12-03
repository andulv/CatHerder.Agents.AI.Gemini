---
type: plan-spec
description: "Plan 079 - Multimodal generation: images, audio and video"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 079 Spec — Multimodal generation: images, audio and video

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: Medium. Dependencies: 071 ordered mapping, 073 options, 076 input contract, 077 for any asynchronous generation.

## 1. Goal

Support verified output modalities through standard MEAI content and narrow supplemental APIs when chat is not the right contract.

## 2. Context / Why

Image response parts are mapped but image generation settings are absent. Audio and video output are rejected; native generation capabilities differ by model and API.

## 3. What We Want To Achieve (Outcomes)

- Model/API capability matrix for image, audio/TTS and video generation.
- Verified image generation request settings and output mapping where supported.
- Audio/video generation paths only when an appropriate API and contract exist.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

No claim that all modalities are supported by Interactions. Prefer official SDK capabilities and standard MEAI interfaces; do not force long-running media jobs into IChatClient. Limit size/time/cost, opt in to live generation, preserve content ordering and MIME validation.

## 5. Out of Scope

Media editing UI, storage/streaming playback in parent app, unrelated realtime voice sessions, new external orchestration.

## 6. Implementation Notes

First classify each modality as Interactions support, supplemental GenerateContent/SDK support, separate async service, or unsupported. Do not implement a speculative wrapper where no stable documented contract exists.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
