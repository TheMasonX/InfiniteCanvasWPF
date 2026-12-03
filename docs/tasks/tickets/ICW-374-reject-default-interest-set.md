---
id: ICW-374
author: Copilot
key: ICW-374
title: Reject invalid default viewport interest sets
status: Proposed
type: Bug
priority: P2
tags:
  - coordinator
  - validation
  - viewport
dependsOn: []
related:
  - ICW-143
  - ICW-373
links:
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-374 Reject invalid default viewport interest sets

## Summary

`default(ViewportInterestSet)` bypasses constructor guards and leaves its key sets null.

## Scope

- Reject default input at the publication boundary or make the default value valid.
- Keep `ViewportInterestSet.Empty` as the explicit empty-set contract.
- Add direct tests for default and empty values.

## Acceptance Criteria

- Publishing a default value cannot cause a later null dereference.
- Invalid input produces the repository-standard explicit error.
- Empty interest publication retains its current cancellation behavior.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- The constructors reject null sets. The struct default bypasses those constructors.
- This contract issue is separate from atomic snapshot publication.

## Related Tasks

- ICW-143.
- ICW-373.
