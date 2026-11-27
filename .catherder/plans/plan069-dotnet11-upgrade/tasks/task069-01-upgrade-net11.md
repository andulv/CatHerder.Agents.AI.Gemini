---
type: task
description: "Task 069-01 — target .NET 11 and adapt CatHerder.Agents.AI.Gemini to current package APIs"
status: implemented
created: 2026-11-27T01:54:58+01:00
updated: 2026-11-27T02:16:00+01:00
---
## Required Context
- `nuget-manager`
- `plan-task-standards`
- `AGENTS.md` and `.agents/` project instructions

## Objective

Move all active Gemini package projects to `net11.0` and adapt current MAF/Extensions package API changes without changing the package boundary.

## Scope

Project/framework pins, package-compatibility source/test edits, and relevant active .NET output-path references in this repository.

## Steps

1. Create/use the submodule upgrade branch under SDK 11.0.100.
2. Replace active `net10.0` targets with `net11.0`.
3. Restore with the parent's refreshed package graph and fix compatibility failures.
4. Build, run unit tests, and pack; do not run live tests without funded credentials.
5. Commit intended source/plan verification changes with this task ID.

## Verification

- `dotnet build CatHerder.Agents.AI.Gemini.slnx` exits 0 under SDK 11.0.100.
- `dotnet test tests/CatHerder.Agents.AI.Gemini.UnitTests` exits 0.
- `dotnet pack src/CatHerder.Agents.AI.Gemini` exits 0.
- Active project/config search has no `net10.0` target/path hits.
- `git diff --check` exits 0.

---

# Execution

## Executor Notes
By: pi @ 2026-11-27T02:16:00+01:00

- Changed the library and both test projects from `net10.0` to `net11.0`.
- .NET 11 restore emitted NU1510 for `Microsoft.Extensions.Logging.Abstractions`; removed that existing reference with `dotnet remove package` because the assembly is supplied by the .NET 11 shared framework.
- No live Gemini API calls were made.

## Executor Verification
By: pi @ 2026-11-27T02:16:00+01:00

- SDK 11.0.100 restore and full solution build: passed, 0 warnings/errors.
- Gemini unit tests: passed 93/93 on `net11.0`.
- Package pack: passed; created `CatHerder.Agents.AI.Gemini.0.1.0-preview.1.nupkg`.
- Active search for `net10.0`: no matches (build/obj/data excluded).
- `git -c core.whitespace=cr-at-eol diff --check`: passed. The CR-at-EOL configuration is needed for this repository's pre-existing CRLF project files.

## Reviewer Verification

## Review Notes
