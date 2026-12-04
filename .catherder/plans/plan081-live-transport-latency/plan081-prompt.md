---
created: 2026-12-04T18:10:00+01:00
updated: 2026-12-04T18:10:00+01:00
---
# Plan 081 Prompt

## Original prompt

(After plan 074's synthetic transport comparison, and live runs from the parent's plan 250:) "Let's
look a bit more at gemini generateContent vs. interactions. Is generateContent always quicker?"
"Is everything else the same between them? Do we use them in same environment (as chatclient in
agent, tools)?" — "Write this as plan to gemini submodule, commit and push."

## Interpreted prompt

Plan a live, controlled latency comparison of the Interactions client and the official
Google.GenAI GenerateContent adapter under identical agent conditions (same model, prompt, tools,
thinking setting, non-streaming agent loop), and act on what it shows: find out whether the
seconds-per-request gap measured in the parent's benchmark is a property of the API, of our
client's request shape (always-on `thinking_summaries`, default thinking level), or of request
variance, and remove the gap if it is ours. Planning only; execution is a separate dispatch.
