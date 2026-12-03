---
id: ICW-374
author: Copilot
key: ICW-374
title: Reject invalid default viewport interest sets
status: Done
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
updated: 2026-12-03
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
- Result: GitHub Actions run 47061317810 passed: Core 250/250, Windows 64/64, solution build 0 warnings/0 errors, benchmark build 0 warnings/0 errors, task validation, and whitespace checks. The default and explicit-empty regression tests are included.

## Notes

- The constructors reject null sets. The struct default bypasses those constructors.
- This contract issue is separate from atomic snapshot publication.

## Related Tasks

- ICW-143.
- ICW-373.


## Implementation slice, 2026-12-03

`ViewportInterestSet.IsInitialized` distinguishes the uninitialized struct default from the explicit `ViewportInterestSet.Empty` value. Membership queries on the default value are safe and return false. `TileWorkCoordinator.PublishInterestSet` rejects the default value with an actionable `ArgumentException`; explicit empty publication retains its existing cancellation behavior.
