---
id: ICW-324-noise-seam-reconciliation
author: InfiniteCanvas Agent
key: ICW-324
title: Reconcile background noise seamlessness and ICW-129 status
status: Done
type: Task
priority: P2
tags:
  - noise
  - determinism
  - tile-generation
  - fastnoise
dependsOn:
  - ICW-129
related:
  - ICW-050
  - ICW-128
links:
  - src/InfiniteCanvas.Rendering/SampleImageGenerator.cs
  - docs/tasks/tickets/ICW-129-fastnoise2-background-noise.md
  - docs/requirements/functional-requirements-and-invariants.md
  - docs/audits/audit-synthesis-reconciliation-26-08-04-22-15-00.md
created: 2026-08-04
updated: 2026-08-10
---

# ICW-324 — Reconcile background noise seamlessness and ICW-129 status

## Summary

This task reconciled the intended noise requirement and the earlier ICW-129 status conflict. The user later reported visible tile seams. The prior evidence did not include an adjacent-payload reference test, so it did not prove the claimed behavior.

ICW-129 is now In Progress and owns the seam correction and regression coverage. This task remains Done because it records the requirement and the ownership decision. It has no source implementation scope.

## Scope

- Use one scene noise seed for every background tile and requested mip.
- Normalize every tile and mip against the same configuration-independent FastNoise2 range.
- Keep `annotationSeed` and detail seeds per tile. They are separate from the background field.
- Define the reference-payload boundary test for ICW-129.
- Record that ICW-129 owns implementation and regression validation after a user-reported seam defect.

## Acceptance Criteria

- ICW-129 has one consistent In Progress status in the ticket and live trackers.
- The requirements registry defines the global-seed and world-position-only field invariant.
- ICW-129 contains the exact reference-payload acceptance test before its closure.
- ICW-129 preserves annotation and tile-detail seed semantics.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter "SampleImageGenerator"`
- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Prior result: focused generator tests passed 34/34. This test set did not compare adjacent payloads against a wider world-space reference.
- Reconciliation update, 2026-08-10: the user reported tile seam gaps. ICW-129 reopens as the sole implementation owner. Task tracker validation remains required after the status records change.

## Notes

- The scene noise seed is shared only by the background field. Per-tile detail streams preserve ICW-050 deterministic operation isolation.
- Do not create another seam task. Do not change ICW-050 unless the detail-stream contract changes.

## Related Tasks

- ICW-129 (noise delivery, status reconciliation)
- ICW-050 (deterministic tile generation)

