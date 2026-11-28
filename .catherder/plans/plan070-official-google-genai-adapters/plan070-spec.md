---
type: plan-spec
description: "Plan 070 - add supplemental Google.GenAI chat and hosted-file adapters without replacing Interactions blindly"
status: ready
created: 2026-11-28T04:04:00+01:00
updated: 2026-11-28T04:04:00+01:00
---
# Plan 070 Spec — Official Google.GenAI Adapters

## 0. Required Context

- `plan-task-standards`
- `nuget-manager`
- `gemini-api-dev`
- `gemini-interactions-api`
- `AGENTS.md`
- `.agents/project.instructions.md`
- `.agents/catherder.project.instructions.md`
- `project-status-roadmap.md`
- Parent Plan 247, especially `task247-06-gemini-adapter-probe.md`

## 1. Goal

Expose Google.GenAI 2.2's official Microsoft.Extensions.AI chat and hosted-file adapters as supplemental, independently usable package capabilities, while preserving the current Gemini Interactions client as the default and authoritative agent/chat path until compatibility evidence justifies any migration.

## 2. Context / Why

Google.GenAI 2.2 includes official `IChatClient` and `IHostedFileClient` adapters. CatHerder currently uses a custom raw-HTTP Gemini Interactions client because Interactions provides provider-side tools, persisted interaction state, media mapping, code execution, and observed streaming semantics.

This package is the correct ownership boundary for Gemini SDK integration. The official adapters may reduce custom code and enable supplemental workflows such as hosted files and Vertex AI, but replacing Interactions without parity proof would create behavior regressions.

## 3. What We Want To Achieve (Outcomes)

- A direct, verified Google.GenAI dependency in this standalone package.
- Explicit factory/extension APIs for the official GenerateContent-backed `IChatClient`.
- Explicit APIs for the official hosted-file client without exposing unrelated SDK internals.
- Offline contract tests covering message/media/content mapping and lifecycle/disposal behavior.
- A parity matrix documenting retained, unsupported, or unverified Interactions behaviors.
- Optional credential-gated live tests that remain skipped by default.
- Clear package documentation that the official adapter path is supplemental and not an automatic replacement for Interactions.

## 4. Key Principles / Constraints

- Keep this repository independent from the main CatHerder application.
- Preserve the existing `GeminiInteractionsChatClient` and its public behavior unless a separate migration decision is made.
- Do not silently switch CatHerder provider behavior or default endpoints inside this plan.
- Keep low-level SDK/interactions DTOs internal unless a concrete package API requires exposure.
- Prefer official `AsIChatClient()` and `AsIHostedFileClient()` adapters over duplicating their conversion logic.
- Keep live tests credential-gated and skipped by default; no paid live call is an acceptance requirement for offline completion.
- Use the .NET CLI for package additions/updates and verify NuGet package versions.
- Record limitations instead of claiming equivalence where Interactions features are not supported by the official adapters.

## 5. Out of Scope

- Replacing `GeminiInteractionsChatClient` as CatHerder's default agent client.
- Editing parent CatHerder provider selection or updating its submodule pointer.
- Rewriting Interactions request/response DTOs or SSE reducers.
- Production package publication or NuGet ownership/repository metadata work.
- An unconditional commitment to live Vertex AI or AI Studio behavior where credentials are unavailable.
- Google model catalog behavior outside the new official-adapter APIs.

## 6. Implementation Notes

- Begin with contract research and a parity matrix before writing public APIs.
- Favor extension methods around user-created `Client`, `Models`, or `Files` objects, plus narrow factory overloads for API-key configuration.
- Keep official-adapter factories separately named from existing `CreateGeminiInteractionsChatClient` methods.
- Hosted-file APIs should use Microsoft's `IHostedFileClient` contract and avoid reimplementing file upload/download/state.
- Add tests for adapter metadata, disposal ownership, request mapping, unsupported content behavior, and hosted-file lifecycle only where behavior is stable.
- If an implementation proves no material benefit or cannot preserve the supplemental boundary, stop and record the finding rather than adding a fragile API.

## 7. Open Questions

1. Does the official GenerateContent adapter replace the Interactions client? (resolved: no; it is supplemental unless a future parity review explicitly changes that decision.)
2. Should hosted files use the SDK's official `IHostedFileClient` adapter rather than custom wrappers? (resolved: yes.)
3. Are live Gemini API calls required for normal CI? (resolved: no; preserve credential-gated integration tests and rely on offline tests for completion.)
4. Where will parent CatHerder consume a successful adapter? (resolved: outside this plan; parent Plan 247 owns that decision and submodule-pointer update.)
5. What happens if parity research disproves the expected benefit? (resolved: mark the applicable task blocked with evidence or complete a research-only result without forcing a public API.)
