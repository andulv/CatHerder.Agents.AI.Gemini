---
type: plan-spec
description: "Plan 076 - Hosted-file integration and multimodal input"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 076 Spec — Hosted-file integration and multimodal input

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: High. Dependencies: 070 already implemented; 071 and 073 for mapping/options; coordinate replay with 072.

## 1. Goal

Reuse hosted files in Interactions and extend verified multimodal input support.

## 2. Context / Why

Official IHostedFileClient now supports file lifecycle, but Interactions rejects HostedFileContent and video; large inline base64 payloads add upload and serialization cost.

## 3. What We Want To Achieve (Outcomes)

- Verified hosted-file references usable through Interactions where supported.
- Video input and documented media-resolution options with explicit model/format limits.
- Clear file ownership, expiry, reference validation and tool-result media semantics.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Reuse official SDK for upload/delete. Do not auto-upload or delete user files without explicit host policy. No arbitrary URI fetching by the provider. Do not confuse Files API IDs with downloadable URLs or cross-project credentials. Preserve inline media behavior and reject unsupported types.

## 5. Out of Scope

File search/RAG (080), output generation (079), automatic host storage/cache policy.

## 6. Implementation Notes

Verify accepted Interactions file reference shapes and whether uploaded files can be used in function results versus user input. If a feature is unsupported at the pinned revision, keep explicit rejection and record a no-go result.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
