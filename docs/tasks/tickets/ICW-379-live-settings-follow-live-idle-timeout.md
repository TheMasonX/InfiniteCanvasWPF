---
id: ICW-379
author: Copilot
key: ICW-379
title: Group live controls and add an optional follow-live idle timeout
status: In Progress
type: Improvement
priority: P2
tags:
  - live-inspection
  - live-settings
  - navigation
dependsOn: []
related:
  - ICW-368
  - ICW-387
links:
  - src/InfiniteCanvas.App/MainWindow.xaml
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Live.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-379 - Group live controls and add an optional follow-live idle timeout

## Summary

The app places live mode, interval, speed, and Follow Live End in the display options panel. Manual selection and pan do not pause follow mode.

Group live controls under Live Settings. Add an optional idle timeout that restores follow mode after inactivity.

## Scope

- Group live mode, interval, speed, and Follow Live End in a Live Settings section.
- Pause Follow Live End after defect selection or manual canvas pan.
- Add an optional idle timeout with a default delay of 30 seconds.
- Scope timer activity to the live canvas and follow controls.
- Keep unrelated app activity from resetting the timer.
- Persist live mode, interval, speed, Follow Live End, timeout enablement, and delay in the user config.

## Acceptance Criteria

- The panel shows live controls under a Live Settings heading.
- Defect selection and manual canvas pan disable Follow Live End.
- When enabled, the idle timeout restores follow mode after 30 seconds by default.
- The user can disable the timeout or change its delay.
- Only interaction with the live canvas and follow controls resets the timer.
- When the timeout is disabled, follow mode remains paused until the user enables it.
- The app loads and saves every Live Settings value through `CanvasUserSettingsStore`.

## Validation

- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj -c Release --no-restore`.
- Result: pass, 0 warnings, 0 errors. Manual runtime interaction remains pending.
- Tracker check: `pwsh -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passes for 264 task files.
- Whitespace check: `git diff --check` passes.
- Manual check: select a defect, pan, wait for the timeout, and verify follow mode resumes only when enabled.

## Notes

- `CanvasControl.Live.cs` subscribes to scene changes only while Follow Live End is enabled.
- `AppendLiveRowAsync` skips a separate render request while follow mode handles the camera update.
- `CanvasControl` owns manual input and the idle timer. `CanvasUserSettingsStore` persists the live controls.
- Finding: the Live Settings panel loads and saves every live option through the existing JSON settings store.
- Manual selection, pan, zoom, scrollbar navigation, and region selection pause follow mode.
- The idle timer uses only canvas input and Live Settings panel input.
- Next step: run the manual timeout and settings restart check in the Windows app.

## Related Tasks

- ICW-368

## Sprint verification, 2026-12-03

Desktop click and drag paused follow, idle resumed it, and reopening the demo restored follow. The runtime probe verified disabled timeout and six-value settings persistence. See [sprint evidence](../../handoffs/2026-12-03-next-sprint-proof-first.md#local-sprint-execution-2026-12-03).


## Multi-viewport ownership clarification, 2026-12-03

Live acquisition and refresh interval may remain host/session settings. Follow Live End is camera-navigation state and must be owned per viewport. ICW-387 covers the pane-local play/pause control, explicit user latch, and independent idle-resume behavior. Do not use the global Live Settings checkbox as the source of truth for every pane's follow state.
