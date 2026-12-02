---
id: ICW-358
author: Copilot
key: ICW-358
title: Make annotation boxes match the actual defect circle bounds
status: Proposed
type: Bug
priority: P1
tags:
  - annotations
  - boxes
  - geometry
  - rendering
  - defects
dependsOn: []
related:
  - ICW-010
  - ICW-042
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-358 - Make annotation boxes match the actual defect circle bounds

## Summary

Adjust box bounds so they match the real screen-space or world-space bounds of the defect circles instead of a visually or numerically mismatched approximation. This keeps the annotation box consistent with the rendered defect footprint and improves selection and label alignment.

## Scope

- Defect geometry and circle generation contracts.
- Annotation box generation and bounds calculation.
- Selection hit testing and label anchoring based on the true defect footprint.
- Visual regression tests for bounding-box parity.

## Acceptance Criteria

- The annotation box matches the true bounding box of the circle-based defect footprint.
- The box remains aligned with the defect geometry during pan, zoom, and re-render cycles.
- The selection and label behavior inherit the correct geometry without extra offset hacks.
- The box and defect footprint remain consistent for repeated generation runs and cache refreshes.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- This is a geometry correctness task, not just a cosmetic spacing tweak.
- The fix should be made in the source of truth for defect bounds and consumed by both rendering and selection logic.
- If a separate circle geometry helper exists, keep one canonical method for the box rectangle generation.

## Related Tasks

- ICW-010
- ICW-042
- ICW-356
