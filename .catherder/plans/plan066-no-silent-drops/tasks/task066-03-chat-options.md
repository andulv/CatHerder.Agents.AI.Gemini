---
type: task
description: "Map or reject ChatOptions"
status: implemented
created: 2026-12-03T18:31:00+01:00
updated: 2026-12-03T18:52:31+01:00
---
## Required Context

Read plan066-spec.md, plan066-implementation.md, the audit and issue #3.

## Objective

Map or reject ChatOptions.

## Scope

Verify current API schema; map ToolMode and Seed; reject unsupported explicit penalties and AllowMultipleToolCalls=false. Add wire-format tests.

## Steps

1. Inspect the existing code and relevant API contract.
2. Implement the scoped behavior.
3. Add or update focused offline regression tests.

## Verification

Run standalone .NET 11 CI and record actual results. Do not call the live API without credentials.

---

# Execution

## Executor Notes

Current API reference confirms generation_config.seed and generation_config.tool_choice; allowed_tools is an object with mode and tools nested in tool_choice. Preserve existing reasoning mapping from Plan 063; model-specific support remains provider-controlled.



## Executor Verification

CI 47167222734: 132/132 unit tests, build zero warnings/errors, pack passed. Seven added cases assert the request schema and reject unsupported options before HTTP. Actual provider acceptance of tool_choice/seed remains to be checked with credentials.

## Reviewer Verification

## Review Notes
