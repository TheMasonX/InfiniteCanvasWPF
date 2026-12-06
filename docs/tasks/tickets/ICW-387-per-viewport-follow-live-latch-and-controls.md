---
id: ICW-387
author: Copilot
key: ICW-387
title: Give each viewport an independent Follow Live latch and pane-local control
status: In Progress
type: Bug
priority: P1
tags:
  - multi-viewport
  - live-inspection
  - navigation
  - ui
dependsOn:
  - ICW-379
related:
  - ICW-368
  - ICW-381
  - ICW-385
  - ICW-386
links:
  - src/InfiniteCanvas.App/MainWindow.Views.cs
  - src/InfiniteCanvas.App/MainWindow.Panes.cs
  - src/InfiniteCanvas.App/MainWindow.xaml
  - src/InfiniteCanvas.App/MainWindow.LiveSimulation.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Live.cs
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
  - docs/audits/infinitecanvaswpf-follow-live-multiview-delta-audit-26-12-03-12-26-30.md
created: 2026-12-03
updated: 2026-12-03
---

# ICW-387 Give each viewport an independent Follow Live latch and pane-local control

## Summary

The control's `FollowLiveEnd` dependency property is instance-local, but the demo binds it only on `CanvasSurface` to one global checkbox. Added map panes have no follow control, default to not following, and disable idle resume in `RegisterPane`. Consequently the operator cannot independently follow the same growing inspection source in two viewports.

The view-source selector also renders integer values (`1`, `2`) rather than the requested human-readable `View 1`, `View 2` labels.

## Scope

- Keep live acquisition/feed enablement as host/session state; make follow-end navigation state belong to each viewport instance.
- Add a play/pause toggle adjacent to each pane's view-source selector. It must control only that pane.
- Display source choices as `View N` (not a bare number or redundant "View" label plus number).
- Separate an explicit user pause/latch from a temporary pause caused by manual navigation. An explicit pause must not be silently undone by the idle-resume timer; manual-navigation pause may resume according to the configured per-view policy.
- Give each viewport its own idle-resume enablement/delay behavior, with a sensible host default. Do not hard-disable it for dynamically registered panes.
- Persist per-pane follow/latch state with viewport configuration if viewport layout/source assignments are persisted. Use stable pane identity or a documented positional migration policy; do not key the latch to the selected data source.
- Preserve source-change, unload, removal, and re-add behavior without stale subscriptions or cross-pane state transfer.

## Acceptance Criteria

- Two controls bound to the same growing source can independently follow or pause.
- With pane A following and pane B paused, a source growth moves A to the new end and leaves B's camera unchanged.
- Toggling play/pause on one pane does not affect any other pane or the shared acquisition timer.
- An explicit pause remains paused after idle. A manual pan/selection pause resumes only when that pane's configured idle policy permits it.
- Changing a pane's selected source does not inherit or mutate another pane's follow state.
- Each selector displays `View 1`, `View 2`, etc.; control labels and automation names identify the pane and action.
- Removing a pane disposes its timer/subscription/interest; reopening persisted pane configuration restores its source assignment and follow state.
- Deterministic Windows tests cover independent follow, pause-vs-idle semantics, source switch, and pane disposal.

## Validation

- Focused Windows STA tests for two panes sharing one test source.
- App Release build, full Core/Windows suites, task validation, and whitespace checks.
- Manual check with live ingestion: play one pane, pause the other, append multiple rows, then exercise manual pan and idle resume independently.

## Notes

- `CanvasControl.FollowLiveEnd` already is a dependency property per control. The first fix is host/UI/settings wiring and the intent model, not duplicating the property in a shared source.
- ICW-379 owns the existing global Live Settings group and idle-resume behavior. Reconcile it with this ticket so global acquisition settings do not accidentally become global camera-follow state.
- ICW-385 owns the shared-session multi-pane integration proof.

## Implementation update 2026-12-04

Each map has an independent Play or Pause button beside its View N selector.
Explicit pause disarms idle resume. Manual navigation retains eligibility only after active follow.
Keyboard navigation now uses the manual pause path. Live arrivals refresh all registered maps.
The settings file stores follow flags by viewport position, matching source assignment ordering.
A deterministic Windows test covers two followers, independent pause, and simulated idle expiry.
Release build passes. Full test results follow in the handoff.
Remaining verification includes source switching, removal, restoration, and interactive desktop input.

## User-requested behavior extension (2026-12-04)

### Start a new inspection already following the new scene end

When a viewport's Follow Live End latch is enabled, starting or loading a new inspection (including regeneration into a new source/session) must initialize that viewport at the new scene's live end. It must not start at the origin and wait for the next appended live row or a post-first-render notification to scroll.

- Preserve the per-viewport follow latch across inspection replacement; do not implicitly enable follow for a paused viewport.
- Once the new source's scene bounds are ready, position each following viewport at the new bottom before its first accepted frame is published.
- Reconnect to the new source/session as required, including the case where loading completes before the control's Loaded event.
- Do not make one viewport's follow state or camera move another viewport.
- A paused viewport must not be forced to the new end by another viewport's follow state.
- Test initial load and explicit regeneration with follow enabled, follow disabled, primary and secondary viewports, and no subsequent live-row append. Assert the first accepted frame already represents the end position.

## December 6 implementation

Apply saved follow flags before rendering. Align every following pane against current bounds before camera capture.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
