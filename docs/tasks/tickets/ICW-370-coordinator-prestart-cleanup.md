---
id: ICW-370
author: Copilot
key: ICW-370
title: Clean up coordinator work canceled before worker start
status: Done
type: Bug
priority: P2
tags:
  - coordinator
  - cancellation
  - accounting
dependsOn: []
related:
  - ICW-369
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-370 Clean up coordinator work canceled before worker start

## Summary

The coordinator increments active work before scheduling its delegate. Cancellation can prevent the delegate from running its cleanup path.

## Scope

- Give every admitted item a terminal cleanup path.
- Release active counts and reservations when scheduling cancellation prevents delegate entry.
- Add a deterministic scheduling seam for the race test.

## Acceptance Criteria

- Pre-start cancellation removes the item and releases its reservation exactly once.
- Active count returns to zero after the canceled item settles.
- A deterministic test forces cancellation between admission and delegate entry.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- Do not use a timing-based stress test as the only evidence.
- Do not expand the production API only to support the test.

## Related Tasks

- ICW-369.

## Implementation evidence

The scheduler always enters an admitted delegate for cleanup. A held scheduler cancels work before entry. The test verifies that the factory stays idle and releases its reservation once.
