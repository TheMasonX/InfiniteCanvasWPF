---
id: ICW-368
author: Copilot
key: ICW-368
title: Keep live append state consistent across row batches
status: Proposed
type: Bug
priority: P3
tags:
  - live-inspection
  - scene-state
  - publication
dependsOn: []
related: []
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-368 Keep live append state consistent across row batches

## Summary

A catch-up append can add rows to scene collections, then stop before bounds, the index, revisions, and notifications publish.

## Scope

- Define the commit policy for multi-row live appends.
- Keep tile, source, bounds, defect, edge, index, revision, and notification state consistent.
- Add a deterministic test for failure or cancellation after one row.

## Acceptance Criteria

- The append policy defines atomic batches or consistent per-row commits.
- A stopped or failed append leaves all published scene state consistent.
- Tests cover a successful multi-row append and interruption after an earlier row.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter FullyQualifiedName~LiveAppend`
- Result: Not run. This ticket records an audit finding.

## Notes

- The audit traced row mutations before the scene-level publication block.
- An interrupted append retains `_pendingRows` and queued defects. A later successful tick may converge the scene state.
- The path belongs to the demo host. Raise priority only if a behavior test disproves recovery or a reusable consumer copies this pattern.
- No runtime failure was reproduced. The test must prove the selected commit policy.

## Related Tasks

- None.

## Implementation evidence

The demo stages generated rows before publishing the catch-up on the dispatcher.
A stop or restart invalidates the batch during generation. A later tick can retry the pending travel.
A running WPF probe stops the batch on its second row and checks the tile count, bounds, revision, and event count.
The retry publishes one scene change and retains unique tile IDs.
Retain the task for a repeatable host test that also asserts report and index contents.
