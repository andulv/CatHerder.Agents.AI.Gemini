---
type: plan-spec
description: "Plan 080 - Additional hosted tools and authentication"
status: ready
created: 2026-12-03T19:19:06+01:00
updated: 2026-12-03T19:19:06+01:00
---
# Plan 080 Spec — Additional hosted tools and authentication

## 0. Required Context

Read AGENTS.md, project instructions, plan-task-standards, the roadmap, and the current source. Baseline: [496c52e](https://github.com/andulv/CatHerder.Agents.AI.Gemini/commit/496c52e25e425b90defa4511fe629f724fac863e); [preview.2 CI](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267). Read the relevant preceding plan contracts. Verify current [Interactions reference](https://ai.google.dev/api/interactions), [streaming documentation](https://ai.google.dev/gemini-api/docs/streaming), [Google SDK](https://github.com/googleapis/dotnet-genai) and [MEAI source](https://github.com/dotnet/extensions) as applicable. Prior review observations are hypotheses until reproduced.

Priority: Low–medium. Dependencies: 073 configuration/auth boundary, 075 annotations, 076 hosted files and 077 lifecycle where applicable.

## 1. Goal

Add only provider-hosted capabilities and authentication paths with clear value and a verified contract.

## 2. Context / Why

File Search and Interactions Vertex authentication may be valuable. Provider MCP, Computer Use and managed agents overlap with CatHerder's own authorization and orchestration and should not be enabled by default.

## 3. What We Want To Achieve (Outcomes)

- File Search/RAG compatibility assessment and opt-in support if viable.
- Verified Interactions authentication/endpoint support or explicit no-go for Vertex.
- Documented go/no-go decisions for provider MCP, Computer Use and managed agents.

## 4. Key Principles / Constraints

Keep Interactions as the default and official Google.GenAI adapters supplemental. Scope is this repository only. Verify the pinned .NET/MEAI/MAF/SDK versions and Api-Revision before coding. Use credential-free CI by default; live tests must be opt-in, bounded and credential-gated. Do not publish or modify the parent repository. Do not mark a task completed until independent review accepts it.

Keep CatHerder's local tool authorization authoritative. No automatic remote MCP connections, managed agents, Computer Use or external side effects. No credential leakage; no custom OAuth flow if official token credential APIs suffice. Scope remote corpus/credentials to caller; do not create/delete resources implicitly.

## 5. Out of Scope

Replacing CatHerder orchestration, granting third-party tools access to user data, implementing provider-managed agents without a separate approved plan, parent authentication migration.

## 6. Implementation Notes

Treat File Search and authentication as independent subtracks. Verify Developer API vs Vertex endpoint and revision availability; official GenerateContent Vertex wrapping is already available, not evidence that Interactions supports Vertex.

## 7. Open Questions

1. Should existing defaults change? (resolved: no; only documented correctness fixes or explicit opt-in features.)
2. Is real API support assumed? (resolved: no; validate exact wire contract and model support in the first relevant task. Unsupported features receive an evidence-backed no-go rather than a speculative implementation.)
3. Are parent integration or paid live checks required to complete offline work? (resolved: no; document them as separate review gates.)
