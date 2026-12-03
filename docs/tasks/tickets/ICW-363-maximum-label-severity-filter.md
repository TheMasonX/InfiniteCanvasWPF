---
id: ICW-363
author: Copilot
key: ICW-363
title: Add a portable maximum severity filter for annotation labels
status: Done
type: Improvement
priority: P1
tags:
  - annotation-labels
  - severity
  - viewport
  - settings
dependsOn: []
related:
  - ICW-354
  - ICW-355
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
  - src/InfiniteCanvas.Core/CanvasItemVisual.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
created: 2026-08-23
updated: 2026-08-23
---

# ICW-363 - Add a portable maximum severity filter for annotation labels

## Summary

Add a maximum severity setting for labels beside the existing label count limit. The portable viewport control applies the filter before label ranking and count limiting.

## Scope

- Neutral visual-provider severity contract in the portable core boundary.
- Severity filtering in `CanvasControl`.
- Demo severity mapping and persisted application setting.
- Slider plus integer text-box control and focused regression tests.

## Acceptance Criteria

- The viewport filters label candidates above the configured maximum severity before ranking and count limiting.
- The filter uses an integer severity scale from 0 through 3, where 3 is Critical.
- The setting uses the existing slider plus integer text-box control.
- The setting persists with the other canvas display settings.
- Non-demo providers remain source-compatible through the neutral contract defaults.
- Filtering remains deterministic and does not change annotation generation.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter LabelSeverity`
- Result: Release solution build passes with 0 warnings and 0 errors. Focused settings validation passes 1/1, Windows consumer-host tests pass 18/18, and the full Windows suite passes 49/49. Full Core validation reaches 244/246 because two settings persistence tests fail to write temporary files due to insufficient disk space.
- Follow-up: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore` passes 247/247 when `TEMP` and `TMP` point to the D drive.

## Notes

- The filter belongs to the reusable viewport path. The demo provider maps its domain severity to the neutral integer contract.
- The selected item does not bypass the maximum severity filter. This keeps the label setting authoritative.
- `CanvasControl` applies the filter before priority ordering and label count limiting.
- The existing `SliderTextBox` now exposes a routed `ValueChanged` event for host controls that need explicit render updates.
- The prior full-Core failures came from the nearly full system drive. The test run passes after temporary files use another drive.

## Related Tasks

- ICW-354
- ICW-355
