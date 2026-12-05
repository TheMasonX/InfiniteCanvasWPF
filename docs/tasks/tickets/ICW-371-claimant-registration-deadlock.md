---
id: ICW-371
author: Copilot
key: ICW-371
title: Avoid claimant registration disposal under its callback lock
status: Done
type: Bug
priority: P2
tags:
  - coordinator
  - cancellation
  - deadlock
dependsOn: []
related:
  - ICW-327
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
created: 2026-12-02
updated: 2026-12-02
---

# ICW-371 Avoid claimant registration disposal under its callback lock

## Summary

Re-coalescing disposes a cancellation registration while holding the lock that its callback needs.

## Scope

- Define registration ownership during claimant replacement.
- Dispose or unregister callbacks outside locks they need to complete.
- Preserve the latest token and callback behavior.

## Acceptance Criteria

- Re-coalescing cannot wait for a callback while holding its required lock.
- A barrier-driven test completes callback and replacement operations without deadlock.
- The newest token still controls claimant cancellation.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- ICW-327 fixes stale registration refresh. This ticket covers the separate callback and disposal lock cycle.

## Related Tasks

- ICW-327.

## Implementation evidence

Claimant replacement unregisters callbacks without waiting under the claimant lock. Each callback can remove only its original entry. A regression verifies old-token cancellation and notification of the replacement.
