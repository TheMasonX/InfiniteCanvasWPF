---
id: ICW-390-pointer-capture-and-drag-state
key: ICW-390
title: Unify pointer capture cleanup and cumulative drag classification
status: Proposed
type: Bug
priority: P2
tags:
  - input
  - pointer-capture
  - gestures
  - interaction-state
dependsOn: []
related:
  - ICW-313
  - ICW-383
  - ICW-386
links:
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Region.cs
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-04
updated: 2026-12-04
---

# ICW-390 — Unify pointer capture cleanup and cumulative drag classification

## Summary

Two related input-state defects remain in CanvasControl:

1. LostMouseCapture currently cancels only region drag. Right-button anchor pan has its own timer and origin state; left drag and scrollbar interaction also own transient state. Capture loss can leave a timer, pointer origin, or process-wide override cursor active.
2. Left-drag classification compares each MouseMove event's delta with a 2px threshold after replacing the previous position. Slow or high-rate pointer movement can pan cumulatively while remaining classified as a click, causing mouse-up to select or clear an item.

The fix belongs in the current control's gesture lifecycle. Do not introduce a generic public IInputHandler hierarchy for this correction.

## Scope

- Define one idempotent cancellation path for left pan, anchor pan, region drag, and scrollbar drag.
- Handle LostMouseCapture for all active gesture states.
- On unload, cancel the active gesture and restore only cursor state owned by this control.
- Track cumulative displacement from pointer-down for click-versus-drag classification.
- Preserve click selection for true clicks and preserve current pan response.
- Ensure capture-loss cleanup does not accidentally commit a region or change selection.

## Acceptance Criteria

- Capture loss during left drag, right anchor pan, region drag, and scrollbar drag leaves no active timer, pointer origin, stale adornment, capture ownership, or override cursor.
- Repeated cleanup calls are safe.
- A 50px drag delivered in 1px move events pans but does not invoke selection.
- A true click still invokes hit testing exactly once.
- Region drag cancellation does not commit the preview.
- Unload followed by reload starts with a neutral input state.
- Windows STA tests use deterministic event/capture transitions; no wall-clock sleeps are needed.

## Evidence

At the audited source point, ViewportHost.LostMouseCapture is wired to CancelRegionDrag only. StopAnchorPan clears the anchor timer, origin, adorner, capture, and cursor, but is not invoked by that loss handler. _pointerMovedDuringDrag is set only when an individual move event exceeds 2px, while _lastPointerPosition is updated after each event.

See T-01 and T-02 in the linked audit for the exact code references and test proposals.

## Next Step

Add behavior tests for capture loss and cumulative drag before changing the gesture implementation.

## Implementation evidence

The control cancels pointer gestures on capture loss and unload.
The pan classifier uses displacement from pointer down and keeps its drag state until release.
Windows tests verify capture transfer during anchor pan and selection preservation after fifty one-pixel moves.
Extend direct capture-loss tests to the remaining gesture types.
