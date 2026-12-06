---
id: ICW-340
author: Copilot
key: ICW-340
title: Publish an atomic material layer plan
status: In Progress
type: Story
priority: P0
tags:
  - external-viewport
  - layers
  - frame-publication
  - rendering
dependsOn:
  - ICW-339
related:
  - ICW-337
  - ICW-316
  - ICW-328
  - ICW-343
links:
  - docs/audits/viewport-material-inspection-readiness-delta-2026-08-07.md
  - docs/audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md
  - docs/audits/external-material-source-annotation-readiness-audit-26-08-08.md
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasFrame.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-07
updated: 2026-08-22
---

## Summary

Publish raster content and interactive material layers as one accepted frame plan.
The current control publishes raster and view-model state before the host composes tile-grid and annotation layers, and the active raster input loses complete tile identity.

## Scope

- Define an immutable ordered layer plan with visibility and revision data.
- Carry complete source, tile, layer, content revision, and mip identity in each material payload input.
- Include raster, background material, defect imagery, tile grid, annotations, labels, selection, and pixelometer provenance as applicable.
- Include tile `Priority` for generic overlap ordering.
- Draw higher-priority tiles on top, then draw the higher tile ID on top for equal priorities.
- Keep camera-specific geometry and validation outside the canvas contract.
- Include neutral annotation kind, order, style, label policy, and optional presentation data.
- Move frame acceptance and layer publication behind one control boundary.
- Preserve the persistent shell and composition-fenced buffer lifecycle.
- Add rejected-frame and layer-order regression tests.

## Acceptance Criteria

- One captured camera and source snapshot produces the raster and every layer input in the plan.
- The control accepts or rejects the complete plan as one unit.
- A rejected plan updates neither raster nor overlay state.
- Layer order and visibility are deterministic and independently testable.
- The plan carries the semantic identity from ICW-339.
- The plan preserves complete tile identity through raster composition. Equal tile IDs with different source, revision, or mip values remain distinct.
- Existing zero-copy buffer fencing remains valid through the new publication path.
- Regression tests prove that colliding tile IDs do not replace each other's payloads.
- Regression tests prove priority ordering independently of input order.
- Regression tests prove the higher tile ID wins equal-priority overlaps.
- Regression tests publish defect, marker, and region data through one neutral adapter.
- A host callback failure has a defined contract. The test either proves transactional rollback of callback-owned visuals or records compensating cleanup and leaves raster and view-model state unchanged.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter "FullyQualifiedName~CanvasControlConsumerHost|FullyQualifiedName~FrameShell"`.
- Result: `CanvasFrame` carries an ordered layer plan. `CanvasControl` invokes `FrameLayersPublishing` after stale checks and before raster and view-model mutation. The consumer-host suite passes 14/14, including rejected semantic frames and layer-order checks. Layer content rollback after a host callback failure remains pending.
- Evidence update, 2026-08-10: focused Windows host, external viewport, and zero-copy tests pass 37/37. The full Windows Release suite passes 45/45. Test discovery found no callback-failure test. These passing tests do not define throw behavior.

## Notes

The external layer list and dirty-layer rules require product confirmation. Keep the contract source-neutral and avoid application-specific visual classes. The current callback boundary does not provide rollback for partial host visual mutation. Add a failure-injection test before marking this task complete.

### Agent Guidance

Start with deterministic failure-injection consumer-host tests at both publication boundaries. Current `PublishFrame` calls `EnsureFrameShell`, then invokes `FrameLayersPublishing` before committing `_lastPublishedIdentity` and `_hitTestFrame`. Its catch calls `ClearRegisteredItemVisuals`, which clears registrations from the previously accepted frame too. After the preparation callback succeeds, the control commits identity/hit-test state and calls `UpdateAnnotationLayer` before assigning the new raster and applying the ViewModel frame. `UpdateAnnotationLayer` invokes host-owned `ICanvasItemVisualProvider` methods; if one throws, the accepted identity/hit-test/overlay state can diverge from the old raster/ViewModel. Do not catch and ignore either failure.

Choose and document one contract before moving production code:

- The callback is a preparation operation that cannot mutate host visuals before success.
- The callback returns or registers an explicit compensating cleanup operation.
- The control owns all layer publication and removes the mutating callback boundary.

An ordinary event cannot roll back arbitrary host mutations. The test must inject a callback that mutates one host-owned visual and then throws. Assert the selected contract for raster source, view-model state, selection, registered visuals, frame identity, and host visual cleanup. Do not claim atomic publication while any of these outcomes remain unspecified.

## Latest Audit Findings

- [F-001, full tile identity is lost before raster composition](../../audits/external-material-inspection-readiness-audit-26-08-08-12-35-58.md)
- [F-005, tile overlap has no generic priority policy](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md)
- [F-006, external heterogeneous annotations lack an adapter boundary](../../audits/external-material-source-annotation-readiness-audit-26-08-08.md)

## Related Tasks

## Audit Synthesis Update, 2026-08-22

Document the `FrameLayersPublishing` failure contract before claiming atomic publication.
Add a mutating failure-injection test that throws after each relevant publication step.
The test must verify raster, layers, selection, tooltip registrations, frame identity, and view-model state after the throw.

- ICW-337
- ICW-339
- ICW-316
- ICW-328
- ICW-343

## Implementation Update, 2026-08-22

`FrameLayersPublishing` now acts as a preparation callback.
The control invokes it before accepted frame identity, raster, layer, selection, tooltip, and view-model state changes.
The callback must not mutate host visuals that the control cannot clean up.
If the callback throws, the control removes registered callback visuals, detaches a new shell, preserves the prior accepted frame, and rethrows the error.
The consumer-host failure regression passes.

The contract does not roll back direct mutations to host-owned visuals.
Hosts must perform such mutations after successful preparation or provide their own compensation.

## Independent audit extension (2026-12-04)

The preparation-failure catch calls ClearRegisteredItemVisuals for the entire registration set. This may clear tooltip associations belonging to the previously accepted annotation frame, not just temporary registrations made during the failed preparation. The accepted raster and annotation elements can remain visible while the previous annotation tooltips have been removed.

Add a regression that publishes a tooltip-bearing annotation frame, injects a next-frame preparation callback that registers a temporary visual and then throws, and verifies:
- the previously accepted raster and annotation remain;
- the previous annotation's tooltip registration remains functional;
- the temporary callback registration is removed;
- the callback exception is still surfaced.

This is distinct from the existing test, which verifies only ViewModel item preservation and removal of the temporary registered visual. The prep-only callback policy remains correct; the cleanup scope needs to be narrowed or restored transactionally.


### Current-source audit delta — 2026-12-04

The earlier Agent Guidance described the preparation callback as running after freshness identity and hit-test state were committed. That ordering is stale: the callback currently runs first, after shell creation but before identity/hit-test mutation. Its catch still clears all registered item visuals, including prior accepted tooltip registrations.

A separate atomicity gap follows a successful preparation callback: `PublishFrame` commits `_lastPublishedIdentity` and `_hitTestFrame`, then invokes `UpdateAnnotationLayer`. That method calls host-provided `CanProvide`, `GetSeverity`, `GetPriority`, and `GetVisual` methods before the raster and ViewModel are advanced. A throwing provider can therefore leave a mixed frame. Add failure-injection coverage for both boundaries.



## External Round 6 reconciliation, 2026-12-06

The pane tile-grid viewport is currently updated before `PublishFrame`, while edge/slit overlays update from `FramePublished`. Include the grid in the accepted-frame publication transaction: stage its next viewport and commit only after the control accepts the frame. Add a reject/throw test asserting grid and raster retain the same accepted identity. Treat 1px grid snapping as a separate visual regression. This is an extension of ICW-340, not a new publication owner.

## December 6 implementation

Stage the grid until frame acceptance. Provider callbacks and tooltip changes leave the prior accepted frame intact on failure.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
