---
id: ICW-029-shutdown-lifecycle-race-hardening
author: External Audit (Integration-1)
key: ICW-029
title: Harden shutdown lifecycle to prevent render/regenerate disposal races
status: In Progress
type: Bug
priority: P1
tags:
  - lifecycle
  - shutdown
  - disposal
  - race
  - safety
dependsOn:
  - ICW-P0-TRANSACTIONAL-REGEN
related:
  - ICW-102
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.App/SafeAsyncEventHandler.cs
  - src/InfiniteCanvas.App/App.xaml
  - docs/audits/infinitecanvaswpf-next-round-lifecycle-and-ownership-audit-26-12-03-19-34-40.md
created: 2026-07-25
updated: 2026-12-03
---

# ICW-029 — Harden shutdown lifecycle to prevent render/regenerate disposal races

## Current source reconciliation (2026-12-03)

The original missing-generation-gate step is now present: OnClosedAsync cancels lifetime work, awaits render disposal, waits for _generationGate, then detaches callbacks and disposes the materializer/coordinator. The older summary below records the original defect; do not re-implement that step.

A separate close-ordering gap remains. The WPF Closed event handler starts SafeAsyncEventHandler.Handle, which is async void, and the application does not set ShutdownMode in App.xaml. WPF's default is OnLastWindowClose. When _renderAction.DisposeAsync() is incomplete because a render is active, the Closed handler returns before teardown completes; the last-window shutdown path has no close-cancel gate that keeps the application dispatcher alive until the async teardown task finishes. This is a source-backed lifecycle risk; the exact continuation/dispatcher outcome still needs a Windows STA close test.

## Summary

The original shutdown path canceled lifetime work and drained the render action but did not wait for a concurrent scene regeneration before disposing shared resources. That specific semaphore gap has since been corrected in source. The remaining acceptance surface is to make asynchronous shutdown completion part of the window/application close protocol and prove it under an active render/regeneration.

## Scope

- Keep the existing lifetime cancellation, render drain, and generation-gate wait ordering.
- Move the completion gate to a cancellable Closing path or an explicit application shutdown protocol; do not rely on an unawaited async void operation started from Closed.
- Ensure WPF application shutdown cannot begin before cleanup completes.
- Preserve dispatcher access for teardown operations that update/detach WPF objects.
- Dispose materializer, coordinator, pane registrations, buffers, semaphore, and lifetime token source exactly once.
- Test both active render and active regeneration at close; include the last-window WPF shutdown path.

## Acceptance Criteria

- Closing while render or regeneration is blocked does not cause the application to begin shutdown before awaited cleanup completes.
- The close path has one observable completion Task/state and cannot start twice.
- The generation gate is acquired after cancellation and before dependent resources are disposed.
- No callback reaches a disposed pane/materializer/coordinator; active work and reservations reach zero.
- A Windows STA test proves that the application's Exit/shutdown completion occurs only after cleanup completion.
- Existing coordinator late-worker cleanup tests remain green.

## Original Root Cause (historical)

The initial audit found OnClosed canceled _lifetime and awaited render disposal, then disposed shared resources without acquiring _generationGate. A concurrent RegenerateSceneAsync could still hold that gate while using resources being disposed.

## Implementation Update (2026-08-22)

The coordinator gained a single terminal cleanup path for successful, canceled, failed, and disposed workers. MainWindow shutdown was updated to cancel lifetime work, drain render work, wait for regeneration to release the generation gate, detach callbacks, dispose the materializer before the coordinator, and dispose frame CTS objects. Windows Release suite evidence was 47/47. Full WPF repeated-close stress remained open because the test surface did not instantiate the complete window lifecycle.

## Audit Follow-up (2026-12-03)

- OnClosed calls SafeAsyncEventHandler.Handle(OnClosedAsync,...); the helper is async void and awaits the Task.
- App.xaml does not specify ShutdownMode. WPF documents OnLastWindowClose as the default; automatic shutdown occurs when the last window closes.
- Window.Closing is the cancellable stage; Closed is too late to veto closure.
- Reproduce/verify the dispatcher continuation behavior using an active-render barrier in a Windows STA test before treating the shutdown race as runtime-confirmed.

## Related Tasks

- ICW-P0-TRANSACTIONAL-REGEN
- ICW-102


## Independent audit extension (2026-12-04)

Settings persistence is an additional shutdown failure boundary. OnClosedAsync calls SaveSettings before lifetime cancellation, render drain, generation-gate wait, and disposal. SaveSettings builds/casts selector assignments before its IO/UnauthorizedAccess catches, and the settings store can reject an invalid settings object with ArgumentException. A construction/validation exception is caught by the async event wrapper and skips the rest of teardown.

**Acceptance extension:** settings save failure must be logged/reported but must never skip cancellation, render drain, generation quiescence, callback detachment, or disposal. Add a Windows close test with a deliberately invalid selector/settings state and assert all cleanup still completes.
