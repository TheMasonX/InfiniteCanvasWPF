---
id: ICW-361
author: Copilot
key: ICW-361
title: Add a low-frequency large-noise pass with optional time variation
status: Proposed
type: Improvement
priority: P1
tags:
  - rendering
  - noise
  - low-frequency
  - time-variation
  - background
dependsOn: []
related:
  - ICW-129
  - ICW-357
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-361 - Add a low-frequency large-noise pass with optional time variation

## Summary

Add a low-frequency noise layer that changes over a larger spatial scale and, optionally, over time. This will help create a more natural material feel without introducing too much visual noise at the tile scale.

## Scope

- Low-frequency noise generation for background and image tile materials.
- Optional time-based variation for the low-frequency layer.
- Toggleable runtime control for the effect.
- Cost and performance budget for the larger-scale pass.

## Acceptance Criteria

- A large-scale low-frequency noise pass exists and is visually distinct from the tile-scale noise pattern.
- The effect can be toggled on or off at runtime.
- Time variation is optional and remains controlled to avoid excessive flicker or instability.
- The low-frequency pass does not disrupt tile continuity or the existing background material contract.
- Performance remains acceptable under normal viewport and tile-generation conditions.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- Treat this as a separate layer from the tile-scale material noise. It should operate at a wider spatial frequency and be intentionally more subtle.
- Keep the time-varying option as a controlled toggle with conservative amplitude and period values.
- Avoid coupling the effect to frame timing in a way that creates visible shimmer or constant re-generation churn.

## Related Tasks

- ICW-129
- ICW-357
- ICW-359
