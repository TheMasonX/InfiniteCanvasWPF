---
id: icw-396-pixel-format-and-precision-boundary
key: ICW-396
title: Define pixel-format and precision boundary for shared material
author: External Agent Draft (reviewed 2026-12-06)
status: Done
type: Task
priority: P1
tags:
  - external-audit
  - pixel-format
  - rgb-colormap
dependsOn:
  - ICW-395
related:
  - ICW-343
  - ICW-337
links:
  - docs/tasks/tickets/ICW-343-external-material-and-annotation-adapters.md
  - docs/tasks/tickets/ICW-337-external-material-inspection-readiness.md
created: 2026-12-06
updated: 2026-12-06
---

# ICW-396 — Define pixel-format and precision boundary for shared material

## Provenance

Reviewed proposal derived from the uploaded external-agent audit bundle. The source agent attributes the high-level feature direction to the owner; unresolved technical choices remain open and are not assumed by this ticket.

## Summary

Decision gate: choose minimum required formats and define layout/stride, channel order, precision/range, alpha, color profile, placeholder, cache identity and safe allocation limits. Explicitly reject unsupported formats.

## Scope

Implement only after required decisions in ICW-396 are recorded where applicable. Keep shared raw material separate from per-view presentation.

## Acceptance Criteria

- Format and semantics are explicit before dependent implementation.
- Ambiguous or unsupported input is rejected or handled by documented policy, not silently quantized.
- Behavior tests cover the relevant contract; performance claims include reproducible benchmark evidence.
- No generic plugin/service-locator architecture is introduced without demonstrated need.

## Open Questions

- Supported bit depths and numeric range.
- RGB colormap semantics: channel LUT, scalar projection plus palette, or RGB transfer transform.
- Alpha/premultiplication, ICC/profile and decoder frame policy.
- Built-in palettes vs host-provided/imported palettes.
- Raw/display readout and defect-overlay semantics.

## Validation

Run focused Core/Windows tests, Release build, relevant benchmarks, and task-tracker validation. Report actual execution and environment.

## Related Tasks

ICW-395, ICW-396, ICW-397, ICW-398, ICW-399, ICW-400, ICW-401, ICW-402, ICW-403, ICW-404, ICW-405, ICW-337, ICW-343

## December 6 implementation

Define packed opaque Gray8 and sRGB RGB24 with explicit channel order, no row padding, and format-qualified keys.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
