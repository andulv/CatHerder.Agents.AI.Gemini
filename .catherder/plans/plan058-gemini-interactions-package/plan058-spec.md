---
type: plan-spec
description: "Plan 058 - standalone package extraction and preview release readiness"
status: ready
created: 2026-05-06T15:33:54+02:00
updated: 2026-12-03T19:03:00+01:00
---
# Plan 058 Spec — Package Release Readiness

## 0. Required Context

Read the original prompt, data/legacy-plan058.md, data/legacy-plan058-draft.md, data/package-identity.md, Plans 065–070, and GitHub issue #6. The extraction/parent integration tasks T01–T24 were previously executed and are recorded in the preserved legacy plan.

## 1. Goal

Make the standalone package build, test, pack, and install reliably before a collective review and optional publication.

## 2. Context / Why

The extracted Interactions package now targets .NET 11. Plans 065–068 and 070 change behavior and add supplemental Google.GenAI adapters. The checked-in preview.1 package predates these changes. Build and verify a fresh, distinguishable package.

## 3. What We Want To Achieve (Outcomes)

- Independent restore/build/offline tests/pack in CI, preserving the parent package graph when used as a submodule.
- Inspect the current package and install it in a clean consumer project.
- Preview version, repository metadata, changelog, and a publication checklist.
- Document limitations and provider/MAF compatibility. Live checks stay credential-gated.

## 4. Key Principles / Constraints

Do not publish or modify the parent repository. Keep existing Interactions APIs; document breaking content/failure behavior and the supplemental SDK adapters. Preserve historical evidence. Do not claim live compatibility from mock tests.

## 5. Out of Scope

Actual NuGet publication, ownership confirmation, parent integration/review, and deferred Interactions features.

## 6. Implementation Notes

Use CI for .NET CLI verification; use a temporary consumer outside the source tree and isolated NuGet package cache. Mark the older checked-in package as historical. Increment preview.1 to preview.2; no stable release claim.

## 7. Open Questions

1. Package identity and repository URL? (resolved: CatHerder.Agents.AI.Gemini, existing GitHub repository.)
2. Release version? (resolved: preview.2, with publication gated on collective review.)
3. NuGet owner, final license approval and credentials? (deferred: publisher decides before any actual release.)
