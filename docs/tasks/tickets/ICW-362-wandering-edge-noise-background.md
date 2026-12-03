---
id: ICW-362
author: Copilot
key: ICW-362
title: Add wandering edges with optional edge-only background treatment
status: Proposed
type: Improvement
priority: P1
tags:
  - rendering
  - background
  - edges
  - noise
  - wandering-shape
dependsOn: []
related:
  - ICW-361
  - ICW-357
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-12-02
---

# ICW-362 - Add wandering edges with optional edge-only background treatment

## Summary

Add edge variation to the background image material using low-complexity wandering geometry, such as 1D noise or a few sine-wave offsets. This should only affect tiles within a defined distance of the edge range and should be toggleable on either side of the background image.

## Scope

- Edge-generation helpers for wandering boundaries.
- Per-edge positional variation and optional left/right side treatment.
- Tile filtering so only tiles near the edge range are processed.
- Optional runtime toggles for edge effect direction and enablement.

## Acceptance Criteria

- Wandering edges are generated with a lightweight method such as 1D noise or a low-frequency sine-wave approximation.
- The effect only applies within a configured edge range and does not process the central tile region unnecessarily.
- The edge effect can be enabled on either side of the background image, depending on the desired material look.
- The implementation remains deterministic and does not create excessive per-frame recomputation.
- The effect remains visually plausible without causing obvious seams or artifacts in the center of the material field.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- The key optimization is to only process tiles within a radius or range of the edge region, avoiding full-scene edge evaluation.
- Keep the geometry simple: 1D noise or a few sinusoidal wander terms are enough to create a convincing edge effect.
- This feature should be optional and should not become a default global effect unless a runtime choice makes it so.
- The user requested edge detail near visible material edges on 2026-12-02. ICW-367 tracks integrated visual review.
- Define whether visible edges mean material bounds or viewport bounds before implementation.

## Related Tasks

- ICW-361
- ICW-357
- ICW-360
