---
type: task
description: "Task 070-01 — establish the official-adapter parity matrix and public API contract"
status: implemented
created: 2026-11-28T04:04:00+01:00
updated: 2026-12-03T19:00:00+01:00
---
## Required Context
- `gemini-api-dev`
- `gemini-interactions-api`
- `plan-task-standards`
- Project instructions and roadmap

## Objective

Define what the Google.GenAI 2.2 adapters can and cannot replace, then choose the narrowest supplemental public API that preserves Interactions as authoritative.

## Scope

Research, package API inspection, offline scratch probes, and plan `data/` evidence. No product-project source or package-reference changes in this task.

## Steps

1. Compare `Client`/`Models.AsIChatClient()` with Interactions for text, tools, hosted tools, code execution, reasoning, media, streaming, provider state, and error behavior.
2. Compare `Files.AsIHostedFileClient()` lifecycle and supported operations with current inline-file support.
3. Inspect disposal ownership, AI Studio and Vertex authentication, and package target compatibility.
4. Define proposed public factory/extension method names and unsupported-behavior documentation.
5. Record a go/no-go recommendation for T02 and T03.

## Verification

- `data/adapter-parity-matrix.md` has a cited, behavior-by-behavior comparison.
- Offline scratch probe builds with Google.GenAI 2.2 and demonstrates adapter metadata/mapping without changing project source.
- The proposed API names cannot be confused with `CreateGeminiInteractionsChatClient`.
- T02/T03 go/no-go is explicit and falsifiable; unresolved parity claims are listed.

---

# Execution

## Executor Notes

The source review of official adapters supports the supplemental approach. Use a temporary CI scratch probe because the current execution environment has no .NET SDK or NuGet access. Validate the pinned 2.2.0 package, metadata, request mapping and file adapter without network calls to Google. Obtain the CLI-generated package reference diff separately in the same CI run.

## Executor Verification

CI [47168596114](https://github.com/andulv/CatHerder.Agents.AI.Gemini/actions/runs/47168596114): exact Google.GenAI 2.2.0 restored; scratch probe passed text and hosted-file metadata mapping and reuse after borrowed adapter disposal. CLI-generated package-addition diff captured. Proceed with both supplemental adapters. No live API calls; collective review pending.

## Reviewer Verification

## Review Notes
