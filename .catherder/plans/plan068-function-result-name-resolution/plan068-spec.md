---
type: plan-spec
description: "Plan 068 - function_result name resolution: read a name stored as a JSON element (persisted-and-reloaded results), and make the session-independent AdditionalProperties[\"name\"] contract explicit for continued requests"
status: ready
created: 2026-10-29T19:50:00+01:00
updated: 2026-12-03T14:00:00+01:00
---
# Plan 068 Spec — Function Result Name Resolution

## 0. Required Context

- `plan-task-standards`; this submodule's `.agents/` instructions.
- [`plan068-prompt.md`](plan068-prompt.md)
- [`data/findings-2026-10-29.md`](data/findings-2026-10-29.md): both bugs, with code locations and the
  live reproductions.
- `src/CatHerder.Agents.AI.Gemini/GeminiInteractionsChatClient.cs` (`ResolveFunctionName`,
  `TryResolveFunctionNameFromSession`, the function-name map).
- Related: plan067 (built-in tool content) and plan065 (function-name map pruning).

## 1. Goal

A function result's name resolves whenever the caller supplied it, whatever the result's history —
freshly created, or persisted and read back — and whether or not MAF's session is present.

## 2. Context / Why

The parent repo's live trials found that a continued Gemini request fails when the caller is not MAF's
`ChatClientAgent` with a live session, and that a name stored on a reloaded result is ignored because
it is a `JsonElement`, not a `string` (findings). Any host that persists conversations hits the second;
any non-MAF host, or a MAF host after a restart, hits the first.

## 3. What We Want To Achieve (Outcomes)

- `AdditionalProperties` `name` / `function_name` / `functionName` are read when the value is a `string`,
  a string-valued `JsonElement`, or a string `JsonNode`.
- A unit test round-trips a `FunctionResultContent` through `AIJsonUtilities.DefaultOptions` and sends
  it in a continued request; the name resolves.
- The README documents `AdditionalProperties["name"]` as the session-independent contract for results
  sent without their calls (continued conversations), and the session map as an optimization.
- Existing name-resolution tests keep passing; plan065's pruning is unchanged.

## 4. Key Principles / Constraints

- The name requirement stays: the live API rejects name-less results.
- No change to the order of resolution sources.
- Offline unit tests are the default check.

## 5. Out of Scope

- Persisting the session map (a host concern).
- Plan067's built-in tool content.

## 6. Implementation Notes

Direction only: a small `TryReadString(object?)` helper used for the three keys; the test builds the
result, serializes and deserializes it, and sends it with `ChatOptions.ConversationId` set and no
matching `function_call` in the request.

## 7. Open Questions

1. Should the client also accept the name from `FunctionResultContent.RawRepresentation` when it is a
   step it produced? Recommendation: no — keep one documented contract. (resolved: no; preserve the documented metadata contract and existing precedence).
