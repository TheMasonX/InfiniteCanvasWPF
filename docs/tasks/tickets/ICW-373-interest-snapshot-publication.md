---
id: ICW-373
author: Copilot
key: ICW-373
title: Publish coherent viewport interest snapshots
status: Proposed
type: Bug
priority: P2
tags:
  - coordinator
  - concurrency
  - viewport
dependsOn: []
related:
  - ICW-143
  - ICW-205
links:
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-373 Publish coherent viewport interest snapshots

## Summary

A cancellation callback reads the mutable interest struct without the lock that protects publication.

## Scope

- Define ownership for published interest sets and their member collections.
- Publish and read one coherent snapshot across coordinator and callback paths.
- Preserve visibility and no-flash cancellation decisions.

## Acceptance Criteria

- A callback cannot observe a mixed snapshot or caller-mutated collection.
- Concurrent publication and claimant cancellation preserve the documented membership decision.
- Tests cover replacement during callback reads and keep existing priority behavior.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- The audit found the callback path reads membership without `_lock`.
- Choose immutable ownership or an equivalent atomic snapshot contract.

## Related Tasks

- ICW-143.
- ICW-205.
- ICW-374.
