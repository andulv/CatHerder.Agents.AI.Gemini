---
created: 2026-10-29T12:30:00+01:00
updated: 2026-10-29T12:30:00+01:00
---
# Plan 067 Prompt

## Original prompt

(From a CatHerder parent-repo session on the plan225 conversation-runtime prototype. That
session found that the parent's history validator rejects a Gemini turn in which a built-in
tool ran: the client puts an informational `FunctionCallContent` and its
`FunctionResultContent` into one assistant message. The user then asked:)

> Tangential: The gap you found between gemini and other providers: We have developed gemini
> interactions submodule we use, and maintain it. It is immature and experimental. Can this be
> due to bad / nonstandard implementation in our module?

(The answer: yes. MEAI 10.11 has dedicated content types for server-side tools, and the
official OpenAI, Anthropic and Google.GenAI adapters use them. This client maps built-in
tools to function content instead. The findings are in `data/findings-2026-10-29.md`. Then:)

Make a plan for this in the submodule, include all relevant info and findings from above

## Interpreted prompt

Make a plan in this submodule to represent Gemini built-in (server-side) tool calls and
results with MEAI's hosted-tool content types, as the official adapters do, instead of as
informational `FunctionCallContent` / `FunctionResultContent`. Include all relevant findings
and evidence from the parent-repo session.
