---
id: ICW-366
author: Copilot
key: ICW-366
title: Add deadbanding for severity-based annotation label visibility
status: Proposed
type: Improvement
priority: P2
tags:
  - annotations
  - labels
  - stability
dependsOn: []
related:
  - ICW-363
  - ICW-348
links:
  - src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs
  - src/InfiniteCanvas.Rendering/AnnotationLabelProvider.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-366 - Add deadbanding for severity-based annotation label visibility

## Summary

The user reports that annotation labels jump in and out during inspection. Add a severity deadband so small frame changes do not cause repeated visibility changes.

## Scope

- Measure label membership changes during camera movement and live scene updates.
- Measure label membership changes during camera movement and live scene updates.
- Define entry and exit thresholds for severity-based label visibility.
- Apply the configured maximum severity as a strict ceiling.
- Preserve the severity filter, priority order, and configured label count.

## Acceptance Criteria

- A fixed slow navigation path records label membership changes before and after the policy.
- Labels near the severity cutoff do not repeatedly appear and disappear during small successive frame changes.
- Significant viewport or provider changes still update the displayed label set.
- An explicit maximum severity change takes effect immediately.
- Scene replacement clears retained membership state.

## Validation

- Command: focused selector tests and a Windows visual review with live inspection enabled.
- Result: pending implementation and baseline measurement.

## Notes

- `CanvasControl` ranks and caps label candidates for each frame.
- The current path has no temporal membership hysteresis.
- Keep the deadband scoped to severity-based label visibility. Preserve the existing priority and count policies.

## Related Tasks

- ICW-363
- ICW-348

