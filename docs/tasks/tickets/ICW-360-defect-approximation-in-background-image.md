---
id: ICW-360
author: Copilot
key: ICW-360
title: Approximate defect influence in the background image material
status: Proposed
type: Improvement
priority: P1
tags:
  - rendering
  - defects
  - background
  - image-material
  - approximation
dependsOn: []
related:
  - ICW-355
  - ICW-359
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-12-02
---

# ICW-360 - Approximate defect influence in the background image material

## Summary

Include a lightweight approximation of the defect pattern in the background image so the scene feels like a single material field instead of a strict background plus isolated defect overlay. This should help the visual continuity without requiring full defect simulation in the entire background layer.

## Scope

- Background image generation and defect influence approximation.
- Region-level approximation of defect density and intensity.
- Render blending rules between the background material and the main defect layer.
- Performance constraints for a low-cost approximation pass.

## Acceptance Criteria

- The background image reflects a low-cost approximation of nearby defect presence and intensity.
- The approximation improves the material continuity without making the background look artificially uniform or over-processed.
- Defect overlays remain readable and distinct from the approximated background field.
- The approximation remains fast enough for default runtime use and does not create a major performance cliff.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- This should be a lightweight approximation, not a full defect rendering pass.
- Keep the cost bounded so it can be optionally enabled or tuned without destabilizing the main render path.
- The goal is material continuity and visual plausibility, not exact defect reconstruction.
- The user reiterated this visual goal on 2026-12-02. ICW-367 tracks integrated review with edge placement.

## Related Tasks

- ICW-355
- ICW-359
- ICW-357
