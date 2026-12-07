---
id: ICW-375
author: Copilot
key: ICW-375
title: Reconcile the active frame handoff with its architecture contract
status: Done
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
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - tests/InfiniteCanvas.Windows.Tests/ZeroCopyBitmapFactoryTests.cs
  - docs/ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md
  - docs/handoffs/2026-12-06-multi-viewport-render-latency.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-06
---

# ICW-375 Reconcile the active frame handoff with its architecture contract

## Summary

The app draws each frame directly into its own WPF bitmap and freezes it before publication. ADR-0004 and `CanvasFrame` describe this ownership contract.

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

- `dotnet test InfiniteCanvasWPF.slnx -c Release -m:1` passed 276 Core tests and 78 Windows tests.
- The snapshot regression compares the production raster routine against the previous path. It reads the published pixels after factory reuse and disposal.
- A matched Release raster probe measured 18–20% lower median raster time across three frame sizes.

## Notes

- The live probe showed similar median publication time under different system load. It did not establish a reduction in dispatcher stalls.
- Measure presentation during sustained live pan under ICW-385.

## Related Tasks

- ICW-081.
- ICW-315.
- ICW-318.
