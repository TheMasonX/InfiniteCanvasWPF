---
id: ICW-367
author: Copilot
key: ICW-367
title: Review simulated background realism across wandering edges and defect influence
status: Proposed
type: Improvement
priority: P2
tags:
  - background
  - visual-quality
  - defects
  - edges
dependsOn: []
related:
  - ICW-360
  - ICW-361
  - ICW-362
  - ICW-357
links:
  - docs/tasks/tickets/ICW-360-defect-approximation-in-background-image.md
  - docs/tasks/tickets/ICW-361-large-noise-pass-low-frequency.md
  - docs/tasks/tickets/ICW-362-wandering-edge-noise-background.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-03
---

# ICW-367 - Review simulated background realism across wandering edges and defect influence

## Summary

The user requests a more interesting simulated background without excessive render cost. The visual result must connect irregular material edges, low-frequency variation, and defect influence.

## Scope

- Review wandering edges near the visible material boundaries.
- Review low-cost defect influence in the background image.
- Compare the combined result with the current scene using fixed generation settings.
- Preserve deterministic generation and spatial noise continuity.

## Acceptance Criteria

- A deterministic scene shows irregular edge detail near the intended material boundaries.
- The background includes a low-cost approximation of nearby defect presence.
- The edge and defect details read as one material field during viewport navigation.
- The review measures added tile-generation cost and frame timing in matched Release runs.
- The first comparison does not add per-frame regeneration.

## Validation

- Command: manual Windows visual review with fixed scene seed and generation settings.
- Result: pending. Existing tickets cover edge and defect features separately.

## Notes

- Define whether visible edges refer to material bounds or viewport bounds before implementation.
- ICW-360 covers defect influence in the background image.
- ICW-362 covers wandering edge variation.
- ICW-361 covers low-frequency material variation.
- Start with one subtle, deterministic low-frequency field sampled on a world-aligned coarse grid. Interpolate it across tile boundaries.
- Limit edge variation to material boundaries. Keep time variation off in the first comparison.
- Do not add octaves to the existing full-resolution field before measuring.
- The 2026-12-03 local log shows 29.6 to 38.9 ms average frames during a scene with about 16,400 tiles. The `avgGen` field does not isolate noise generation or composition.
- The existing BenchmarkDotNet report records 456.7 ms for noise-only generation and 570.3 ms for full-tile generation at 8192 pixels, mip 0. The run used an i5-6600K and three iterations, so treat it as directional evidence, not an app profile.
- Compare the same Release build, seed, scene, viewport, and camera path. Record frame timing and tile generation, normalization, and composition costs.

## Related Tasks

- ICW-360
- ICW-361
- ICW-362
- ICW-357

