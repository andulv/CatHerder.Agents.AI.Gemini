---
type: task
description: "Verify package contents and independent consumer"
status: implemented
created: 2026-12-03T19:03:00+01:00
updated: 2026-12-03T19:10:35+01:00
---
## Required Context

Read plan058-spec.md, plan058-implementation.md, legacy plan and issue #6.

## Objective

Verify package contents and independent consumer.

## Scope

Add package verification script, use only the freshly generated package in an isolated NuGet cache, inspect dependencies and run a scratch consumer.

## Steps

1. Inspect the current repository and package state.
2. Implement the remaining scoped changes.
3. Run and record the applicable CI checks.

## Verification

Standalone build, offline tests, package creation and independent package validation as applicable. No publication or live API calls.

---

# Execution

## Executor Notes

Fresh package inspected as a ZIP/NuSpec and installed from a temporary isolated local feed/cache. The first independent install caught the MAF extension ambiguity; corrected before final validation. The historical preview.1 binary remains historical.

## Executor Verification

CI [47170542267](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47170542267) on commit `71fe089`: restore and build passed (0 warnings, 0 errors), 149 offline unit tests passed, 11 credential-gated integration tests skipped. Preview.2 pack, contents/dependency inspection and isolated independent consumer restore/build/run passed. No live Gemini calls, parent repository changes or publication.

## Reviewer Verification

## Review Notes
