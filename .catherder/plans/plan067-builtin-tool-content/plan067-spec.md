---
type: plan-spec
description: "Plan 067 - built-in tool content: Gemini server-side tool calls and results use MEAI's hosted-tool content types (WebSearch/CodeInterpreter/base ToolCallContent and ToolResultContent), as the official OpenAI, Anthropic and Google.GenAI adapters do, never informational FunctionCallContent + FunctionResultContent"
status: ready
created: 2026-10-29T12:30:00+01:00
updated: 2026-12-03T18:26:00+01:00
---
# Plan 067 Spec — Built-In Tool Content

## 0. Required Context

- `plan-task-standards`; this submodule's `.agents/` instructions.
- [`plan067-prompt.md`](plan067-prompt.md)
- [`data/findings-2026-10-29.md`](data/findings-2026-10-29.md): the current mapping, the MEAI
  types, the official adapters, the parent reproduction, and the tests and docs to change, with
  evidence.
- Code: `src/CatHerder.Agents.AI.Gemini/Internal/GeminiBuiltInToolBridge.cs`;
  `GeminiInteractionsChatClient.cs` (`MapStep`, `MapModelOutputStep`, `MapTurnContent`,
  `AddFunctionResultInputSteps`, `MapTools`); `Internal/GeminiSseEventReducer.cs`
  (`EmitBuiltInToolCallIfReady`, `EmitBuiltInToolResultIfReady`, `CreateContentsUpdate`);
  `GeminiBuiltInTool.cs`; `README.md` "Built-In Tools".
- Related: [`plan066-no-silent-drops`](../plan066-no-silent-drops/plan066-spec.md) (draft). Its
  question 1 (unknown response types) and its "map or reject" rule for content both touch this
  plan (see question 5).
- Parent context (read-only): the parent persists `ChatMessage`s as JSON with
  `AIJsonUtilities` options, validates history shape before each run on master, and already
  renders `ToolCallContent` / `ToolResultContent` subtypes in its transcript (findings §E).

## 1. Goal

Gemini built-in (server-side) tool activity reaches callers as MEAI hosted-tool content, the way
the official adapters represent it. Function content (`FunctionCallContent` /
`FunctionResultContent`) means only what MEAI means by it: a call the client must answer, and
that call's local result.

## 2. Context / Why

The client maps every `<tool>_call` / `<tool>_result` step to an informational
`FunctionCallContent` plus a `FunctionResultContent`, and both land in one assistant message
(findings §A). MEAI 10.11 has dedicated types for this: `WebSearchToolCallContent`,
`CodeInterpreterToolCallContent` and their results, built on concrete `ToolCallContent` /
`ToolResultContent` bases. The official `Microsoft.Extensions.AI.OpenAI`, `Anthropic` and
`Google.GenAI` adapters use them, and none of them uses `InformationalOnly` (findings §B).

The current shape breaks every consumer that keys on function content (findings §C). In the
parent, the history validator rejects it ("tool result 'g1' does not follow its call",
findings §D). So a Gemini conversation that used web search is very likely refused on its next
run on parent master, and blocked in the parent's plan225 prototype (findings §E). The fault is
in this client, not in the consumers. The README documents the current shape as intended
behaviour (`README.md:70`).

## 3. What We Want To Achieve (Outcomes)

- `google_search` steps become `WebSearchToolCallContent` (`Queries` from `arguments.queries`
  when present; none when the step has no `arguments`) and `WebSearchToolResultContent`
  (`Outputs`, see question 2).
- `code_execution` steps become `CodeInterpreterToolCallContent` (`Inputs`: the code) and
  `CodeInterpreterToolResultContent` (`Outputs`; an error result is recognisable, see question 4).
- `url_context`, `google_maps` and any other built-in `<tool>_call` / `<tool>_result` step follow
  question 1 (recommended: base `ToolCallContent` / `ToolResultContent`, with the Gemini tool
  type in `AdditionalProperties`).
- Each content keeps its call id (call and result pair by `CallId`) and the raw step as
  `RawRepresentation`. Information a caller may need to show, such as `rendered_content` and
  the source titles and URLs, survives a JSON round trip, so it cannot live only in
  `RawRepresentation`.
- The client never creates `FunctionCallContent` or `FunctionResultContent` for a built-in tool,
  and never sets `InformationalOnly`. The built-in marker in `AdditionalProperties` goes, or
  stays only where question 1 needs it.
- Streaming and non-streaming produce the same contents for the same interaction.
- Request side: hosted-tool content in an assistant message (this client's or any other
  provider's) is left out of the request by a named, documented rule, never by a missing case.
  Function content is still mapped as today. Tool messages still carry function results only.
- Every content type the client produces serializes and deserializes with
  `AIJsonUtilities.DefaultOptions`, with no registration by the caller.
- README "Built-In Tools" describes the new representation and calls out the breaking change
  for callers that read built-in tools as `FunctionCallContent`.
- Unit tests cover each mapped tool (streaming and non-streaming), the no-arguments
  `google_search_call`, the request-side skip, and the JSON round trip. They also assert that a
  response with built-in tool use contains no function content. The gated live built-in test
  asserts the content types, not only non-empty text.

## 4. Key Principles / Constraints

- Follow MEAI's vocabulary and the official adapters; align `google_search` and
  `code_execution` with `Google.GenAI`, the closest analogue.
- Function content means "the client must answer this"; nothing else uses it.
- No new public content types unless question 1 decides so. Callers that persist messages must
  not have to register types.
- Known built-in step shapes keep failing fast when malformed (a missing `id` / `call_id` still
  throws).
- Package independence: no `CatHerder.*` dependencies.
- Offline unit tests stay the default check; live tests stay credential-gated.
- A breaking change to the response shape is accepted: the package is a preview in its
  prototype phase. It is documented, not shimmed.

## 5. Out of Scope

- Sending built-in steps back in requests (round-tripping), including their `signature` (see
  question 3).
- Citations and grounding metadata (`annotations`): plan066 question 4.
- Rendering search suggestions (`rendered_content`) in a host. This plan only keeps the data
  available.
- Parent-repo changes (findings §E), each for a parent plan:
  - the submodule bump;
  - transcript names for base `ToolCallContent`;
  - the live check on master;
  - dropping the plan225 prototype's `InformationalOnly` special cases;
  - cross-provider replay after a model switch (findings §F).
- New built-in tools, and the unsupported API features listed by plan066.

## 6. Implementation Notes

Direction only.

- Replace the bridge's two factory methods with a mapper: step type → typed call or result
  content. The reducer and the non-streaming path keep calling one place, so both produce the
  same contents.
- `IsBuiltInToolType` accepts any `_call` / `_result` suffix. Decide with plan066 question 1
  whether unknown suffixes map to base `ToolCallContent` / `ToolResultContent` or fail
  (question 5).
- Request side (`MapTurnContent`, `AddFunctionResultInputSteps`): add explicit cases that skip
  `ToolCallContent` / `ToolResultContent` which are not function content. Put them after the
  function cases, because `FunctionCallContent` derives from `ToolCallContent`. Remove the
  marker-based checks.
- Read `Google.GenAI` 1.27's mapping for `google_search` and `code_execution` (its
  `IChatClient` implementation) before choosing `Outputs` and `Inputs` shapes. Check the
  `code_execution_call` / `_result`, `url_context_*` and `google_maps_*` wire shapes against the
  Interactions reference and a gated live call.
- Tests: rewrite the three unit tests in findings §G, add the round-trip and request-skip tests,
  and extend the live built-in test.
- Tasks could be split like this: response mapping and streaming; request side; docs and tests.

## 7. Open Questions

1. How are `url_context`, `google_maps` and unknown built-in tools represented? Options: (a)
   base `ToolCallContent` / `ToolResultContent`, with the tool type and arguments in
   `AdditionalProperties` and the raw step as `RawRepresentation`; (b) public package subclasses
   (`GeminiBuiltInToolCallContent` / `...ResultContent`), which every caller that persists
   messages must register with `AIJsonUtilities`; (c) web-search types for `url_context`.
   Recommendation: (a). It needs no registration, survives the round trip, and does not claim a
   meaning (c) would get wrong. (resolved: Use base MEAI tool content, with durable tool_type, name and arguments.)
2. What do `WebSearchToolResultContent.Outputs` and `CodeInterpreterToolResultContent.Outputs`
   hold? Options: (a) structured content, such as one `UriContent` or `TextContent` per source
   (title, URL), with `rendered_content` in `AdditionalProperties`, and the output text for
   code execution; (b) one `TextContent` holding the raw result JSON. Recommendation: (a),
   matched to what `Google.GenAI` produces where it maps the same tool. (resolved: Structured UriContent (title metadata) for search, code DataContent and TextContent/ErrorContent for execution; preserve provider-specific fields as JSON metadata.)
3. Should built-in steps stay out of requests? Recommendation: yes, as today. Server-held
   interactions do not need them, and replaying a stateless history works today without them.
   Revisit only if Google requires built-in steps or their signatures in stateless requests.
   (resolved: Omit hosted-tool history from assistant replay; tool-role messages still require local function results.)
4. How is a failed built-in result (`is_error: true`) represented? Recommendation: an
   `ErrorContent` in `Outputs` for the dedicated types, plus `is_error` in `AdditionalProperties`
   for every type. (resolved: ErrorContent for dedicated result outputs; retain is_error metadata for all types.)
5. Order and overlap with plan066. Recommendation: land this plan first. It is small, and it
   removes a probable parent-side failure. Then plan066's unknown-type rule decides question 1's
   "unknown built-in tools" branch, and the request-side skip here is the named rule plan066
   expects. (resolved: Implement hosted mapping first; retain suffix classification for now, revisit under 066. Live tests stay gated.)
