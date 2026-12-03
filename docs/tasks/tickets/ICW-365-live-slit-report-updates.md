---
id: ICW-365
author: Copilot
key: ICW-365
title: Add changing slit reports as live inspection rows arrive
status: To Do
type: Bug
priority: P1
tags:
  - live-inspection
  - slit-reports
  - overlays
dependsOn: []
related: []
links:
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.App/SlitOverlay.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-365 - Add changing slit reports as live inspection rows arrive

## Summary

The user reports that slit reports remain constant after live inspection starts. Source review confirms that live rows extend the slit overlay without adding reports.

## Scope

- Generate report positions for each appended live material row.
- Add those reports to the existing slit overlay.
- Keep report generation deterministic for a fixed scene seed and row index.
- Preserve the report positions already published for earlier rows.

## Acceptance Criteria

- Each appended live row adds slit report data to the overlay.
- The visible report pattern changes as live inspection advances.
- Repeated generation with the same seed and row index returns the same report positions.
- Existing reports remain at the same world positions after later rows arrive.

## Validation

- Command: focused report generation tests and manual live inspection in the Windows app.
- Result: pending implementation.

## Notes

- `LoadDemoReports` creates the initial fixed report set.
- `AppendLiveRowAsync` calls `ExtendTo` but does not add slit reports.
- Match the live update flow used by the web edge reports where practical.

## Related Tasks

- None.

