---
id: ICW-357
author: Copilot
key: ICW-357
title: Match the non-defect image tile noise field to the background image noise field
status: Proposed
type: Improvement
priority: P1
tags:
  - rendering
  - noise
  - image-tiles
  - background
  - blending
dependsOn: []
related:
  - ICW-129
  - ICW-324
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-357 - Match the non-defect image tile noise field to the background image noise field

## Summary

Generate non-defect image tiles from the same noise field as the background image tiles so the two textures blend naturally instead of producing a visible discontinuity. This should improve the visual continuity of the material surface and reduce seams between background and image tile content.

## Scope

- Noise generation for background image tiles and image tile content.
- Shared world-space field contract between background and non-defect tile material.
- Visual blending and seam reduction in the render path.
- Deterministic generation and cache identity consistency.

## Acceptance Criteria

- Non-defect image tiles use the same underlying noise field as the background material.
- The two material layers blend without visible mismatch at their interface.
- Rendered tiles remain deterministic for a fixed seed and viewport state.
- Background and image tile content remain distinct where defects or overlays are present.
- The fix preserves the current tile-generation and cache-accounting contracts.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- The requirement is visual continuity, not a second independent background generator.
- Reuse the same world-space noise source and transform policy so both layers share the same spatial field.
- This task should be implemented before broad visual tuning to avoid mismatched noise field artifacts.

## Related Tasks

- ICW-129
- ICW-324
- ICW-355
