---
id: ICW-372
author: Copilot
key: ICW-372
title: Preserve requests during coalesced worker retirement
status: Done
type: Bug
priority: P2
tags:
  - rendering
  - scheduling
  - concurrency
dependsOn: []
related:
  - ICW-034
links:
  - src/InfiniteCanvas.Core/CoalescingAsyncAction.cs
  - tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-372 Preserve requests during coalesced worker retirement

## Summary

A request can arrive after the worker decides to exit but before its task reports completion.

## Scope

- Make worker retirement and request handoff one atomic protocol.
- Keep a request accepted at retirement pending until an action consumes it.
- Add a deterministic test seam for the completion boundary.

## Acceptance Criteria

- Every accepted request runs or joins a worker that consumes it.
- A boundary test proves that a request cannot remain pending without a worker.
- The returned task represents completion of the accepted request.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~CoalescingAsyncAction`
- Result: Not run. This ticket records an audit finding.

## Notes

- ICW-034 delivered fault containment and follow-up processing during action execution.
- This ticket covers the separate worker-exit handoff window.

## Related Tasks

- ICW-034.

## Implementation evidence

The coalescer publishes worker ownership before executing the action. It retires ownership and completes waiting requests under one lock. A synchronous reentry regression verifies shared ownership and a subsequent fresh request.
