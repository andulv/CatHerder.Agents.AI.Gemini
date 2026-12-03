---
type: meta
description: "Project status and roadmap for CatHerder.Agents.AI.Gemini"
---
# Project Status & Roadmap - CatHerder.Agents.AI.Gemini

Last updated: 2026-12-03T19:04:00+01:00

## Phase Overview

| Phase | Status | Description |
|---|---|---|
| Research | COMPLETE | Interactions API and package-boundary research from Plan 058. |
| Prototype | CURRENT | Preview package exists with unit/integration tests; publish readiness remains. |
| Beta | PLANNED | Stabilize API/schema compatibility, CI, package contents, and docs. |
| Production | PLANNED | Public release discipline, compatibility policy, and operational confidence. |

## Current Focus

- Plans 065–068: implementation and offline tests complete; collective review pending.
- Plan 070: official GenerateContent and hosted-file adapters implemented; package verification in progress.
- Plan 058: standalone CI implemented; preview.2 independent package install and release preparation in progress.
- Parent integration and live-provider review precede any public release.

## Candidate Plans

- Citation annotations and grounding/per-modality usage mapping.
- Interactions file references, file search, MCP and Computer Use.
- Video input, additional output modalities and response generation configuration.
- Interaction lifecycle operations, background and agent APIs.
- Explicit provider storage/retention policy (coordinate with the host).

## Validation
- Default verification: `dotnet build` and `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests`.
- Live integration tests require `GOOGLE_API_KEY` and `GEMINI_INTERACTIONS_MODEL`.
- Standalone .NET 11 CI builds, runs offline unit tests and creates the package. Live checks are opt-in. The latest verified adapter task passed 147 unit tests.

## Open Questions
- Final NuGet owner/account and repository URL before publish.
- Vertex AI authentication timeline.
