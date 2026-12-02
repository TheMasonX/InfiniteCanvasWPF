---
id: ICW-359
author: Copilot
key: ICW-359
title: Add configurable thresholded binary stream overlays for background and image tiles
status: Proposed
type: Improvement
priority: P1
tags:
  - rendering
  - defects
  - threshold
  - overlay
  - binary-stream
dependsOn: []
related:
  - ICW-355
  - ICW-357
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-359 - Add configurable thresholded binary stream overlays for background and image tiles

## Summary

Add a thresholded binary stream effect that can be toggled as an overlay or visual treatment on background and image tiles based on the defect field. Start with a default single-channel threshold stream and make the channel count configurable.

## Scope

- Threshold stream generation and defect-derived signal mapping.
- Multi-channel thresholding support with default N = 1.
- Toggleable overlay/effect layer for background and image tiles.
- Configurable parameter model for channel count and threshold behavior.

## Acceptance Criteria

- A single-channel threshold stream is available by default and remains stable.
- The channel count is configurable and validated by the settings system.
- The threshold overlay can be toggled on and off for the background and image tile material layers.
- The binary stream is derived from defect presence or defect severity in a deterministic way.
- The overlay remains visually legible without losing the underlying image or background noise texture.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- The default stream design should use a single threshold channel to keep the feature simple while leaving room for future multi-channel expansion.
- The effect should operate on the defect-driven field, not as a separate noisy freeform overlay.
- The overlay should be toggleable and remain optional so it does not break the default material look.

## Related Tasks

- ICW-355
- ICW-357
- ICW-360
