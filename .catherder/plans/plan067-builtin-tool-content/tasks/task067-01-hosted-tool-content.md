---
type: task
description: "Implement hosted-tool MEAI mapping, replay and serialization tests"
status: implemented
created: 2026-12-03T18:26:00+01:00
updated: 2026-12-03T18:28:46+01:00
---
## Required Context

Read the plan spec, implementation, findings, mapper, stream reducer and existing tests. See https://ai.google.dev/gemini-api/docs/streaming and Google.GenAI GoogleGenAIChatClient.cs.

## Objective

Hosted tool records must not look like local function invocations.

## Scope

Non-streaming and streaming hosted tool content, request replay, persistence, tests and documentation. No parent repo changes. Unknown suffix policy is retained pending Plan 066.

## Steps

1. Map search and code execution to dedicated types; use base types otherwise.
2. Preserve IDs, provider-specific JSON metadata and raw representations.
3. Emit hosted steps once at completion so arguments/results can accumulate.
4. Skip hosted assistant records explicitly; retain function message semantics.
5. Test the mappings, persistence, request replay and streaming; update README and gated live assertions.

## Verification

Run standalone .NET 11 CI. Live provider tests remain gated.

---

# Execution

## Executor Notes

Issue #2. Resolved spec questions according to the recommendations. The hosted stream may deliver arguments in step.delta after an empty step.start; emit at completion.

## Executor Verification

CI run [47162690101](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47162690101), commit `fa6f17d`: .NET 11 build with 0 warnings/errors, 108/108 unit tests, package creation passed. Updated gated live search assertions but no real API calls. Formal reviewer acceptance remains pending. Existing stored informational-function history may require host migration. Unknown built-in suffix policy remains pending Plan 066.

## Reviewer Verification

## Review Notes
