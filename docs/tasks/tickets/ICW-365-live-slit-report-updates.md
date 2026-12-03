---
id: ICW-365
author: Copilot
key: ICW-365
title: Add changing slit reports as live inspection rows arrive
status: In Progress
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

The user reports that slit reports remained constant after live inspection started. Each appended row now adds deterministic report data.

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

- Command: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`.
- Result: pass, 0 warnings, 0 errors.
- Runtime check: the live scene advanced from 16,396 to 16,452 tiles while slit lines remained visible.
- Manual check: pending. Follow the live end and confirm the latest station appears while earlier stations stay fixed.

## Notes

- `LoadDemoReports` creates the initial fixed report set.
- `AppendLiveRowAsync` adds each report before it extends the material end.
- `AppendLiveReport` derives each row stream from the scene seed and row index.
- `AppendLiveRowAsync` adds each report at the first tile's downweb position.
- Match the live update flow used by the web edge reports where practical.

## Related Tasks

- None.


## Sprint verification, 2026-12-03

Runtime probe verified three new live stations and exact preservation of 4,096 earlier station/value sets. The desktop showed stepped cyan slits at the growing end. See [sprint evidence](../../handoffs/2026-12-03-next-sprint-proof-first.md#local-sprint-execution-2026-12-03).
