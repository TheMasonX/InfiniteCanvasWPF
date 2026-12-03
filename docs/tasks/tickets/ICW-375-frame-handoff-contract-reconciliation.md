---
id: ICW-375
author: Copilot
key: ICW-375
title: Reconcile the active frame handoff with its architecture contract
status: Proposed
type: Improvement
priority: P2
tags:
  - rendering
  - frame-handoff
  - architecture
dependsOn: []
related:
  - ICW-315
  - ICW-318
  - ICW-081
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasFrame.cs
  - src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs
  - docs/ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-375 Reconcile the active frame handoff with its architecture contract

## Summary

The app publishes a frozen bitmap copy, while ADR-0004 and frame documentation describe the composition-fenced zero-copy pool.

## Scope

- Decide whether the app keeps snapshot copying or restores the pool to production.
- Update the ADR, frame contract, task record, and tests to match the chosen path.
- Measure performance only if performance evidence affects the decision.

## Acceptance Criteria

- One documented decision describes the active frame ownership and reuse contract.
- A production-path test validates the selected handoff, not only helper behavior.
- Any performance claim uses a matched Release comparison at representative viewport sizes.
- The selected design preserves compositor safety and stable bitmap lifetime.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter FullyQualifiedName~Frame`
- Result: Not run. This ticket records an audit finding.

## Notes

- The source confirms snapshot copying. The audit did not measure its performance cost.
- Keep the architecture choice open until the required evidence exists.

## Related Tasks

- ICW-081.
- ICW-315.
- ICW-318.
