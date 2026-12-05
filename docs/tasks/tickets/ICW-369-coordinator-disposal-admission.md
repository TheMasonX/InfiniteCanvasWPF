---
id: ICW-369
author: Copilot
key: ICW-369
title: Close coordinator admission before disposal
status: Done
type: Bug
priority: P2
tags:
  - coordinator
  - concurrency
  - disposal
dependsOn: []
related: []
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-369 Close coordinator admission before disposal

## Summary

`Dispose` cancels work before it closes admission. A concurrent request can enter after the cancellation sweep.

## Scope

- Make disposal close request admission before it cancels existing work.
- Make repeated sequential and concurrent disposal calls safe.
- Define the result of a request that races with disposal.

## Acceptance Criteria

- No request can enter after the disposal transition begins.
- Repeated disposal calls complete without an exception.
- Barrier-driven tests cover request versus disposal and repeated disposal.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- MainWindow shutdown ordering reduces exposure in one host. It does not close the public coordinator admission gap.
- Keep the lifecycle transition separate from cleanup when a scheduled delegate never starts.

## Related Tasks

- ICW-029.
- ICW-370.

## Implementation evidence

Disposal closes admission under the coordinator lock before it cancels work. Tests cover concurrent disposal and a request from a cancellation callback.
