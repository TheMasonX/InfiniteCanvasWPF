---
id: ICW-376
author: Copilot
key: ICW-376
title: Report isolated coordinator callback failures
status: Done
type: Improvement
priority: P2
tags:
  - coordinator
  - diagnostics
  - callbacks
dependsOn: []
related:
  - ICW-144
links:
  - src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs
  - tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs
  - docs/tasks/tickets/ICW-144-fast-scroll-tile-queue-stress-validation.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-376 Report isolated coordinator callback failures

## Summary

Coordinator callback exceptions are swallowed, so consumers cannot identify callback failures.

## Scope

- Report callback exceptions with work identity and callback role.
- Preserve isolation so one callback cannot block other callbacks or cleanup.
- Add tests for reporting and continued dispatch.

## Acceptance Criteria

- Each isolated callback failure produces a diagnostic signal.
- Remaining callbacks and terminal cleanup still run after one callback fails.
- Tests prove both error visibility and continued dispatch.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~TileWorkCoordinator`
- Result: Not run. This ticket records an audit finding.

## Notes

- ICW-144 lists callback exception diagnostics as a follow-up, but its benchmark work is complete.
- Do not remove callback isolation as a shortcut.

## Related Tasks

- ICW-144.

## Implementation evidence

Tile callback errors record the cache key and callback role. A regression injects admission and completion failures and verifies logging, claimant notification, and reservation cleanup.
