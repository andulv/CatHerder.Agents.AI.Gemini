---
type: plan-spec
description: "Plan 069 - upgrade CatHerder.Agents.AI.Gemini to .NET 11 and compatible current packages"
status: ready
created: 2026-11-27T01:54:58+01:00
updated: 2026-11-27T01:54:58+01:00
---
# Plan 069 Spec — .NET 11 Upgrade

## 0. Required Context

- `plan-task-standards`
- `nuget-manager`
- `AGENTS.md`
- `.agents/project.instructions.md`
- `.agents/catherder.project.instructions.md`
- `project-status-roadmap.md`
- Parent Plan 246 feasibility record.

## 1. Goal

Target .NET 11 and adapt the Gemini package to the current Microsoft Agent Framework package/API while preserving its independent package boundary and offline-first verification.

## 2. Context / Why

This package is a project reference of CatHerder and must move with the parent .NET 11 graph. Microsoft Agent Framework has current 1.28 releases with possible source/API evolution since 1.22.

## 3. What We Want To Achieve (Outcomes)

- All package/test projects target `net11.0`.
- MAF 1.28 and current test/Extensions dependencies compile through the parent integration.
- Package behavior remains independent of CatHerder application code.
- Unit tests and package build pass; live API tests remain credential/billing-gated.

## 4. Key Principles / Constraints

- Keep low-level Gemini DTOs internal unless a concrete package API requires otherwise.
- Prefer offline tests; do not spend/replenish external API credit.
- Do not publish or merge the branch.

## 5. Out of Scope

- Parent-project source changes, branch merge, package publication, or Gemini live-service verification.

## 6. Implementation Notes

Change active framework pins, apply current centrally managed MAF/Extensions/test package versions from the parent, adapt source/tests only where a verified package API changed, and pack the library.

## 7. Open Questions

1. Must live integration tests pass without credits? (resolved: no; they are explicitly optional and may remain unverified for the billing failure.)
2. Should package dependencies be forced to prerelease? (resolved: prefer 1.28 stable; document only necessary preview exceptions from the parent graph.)
