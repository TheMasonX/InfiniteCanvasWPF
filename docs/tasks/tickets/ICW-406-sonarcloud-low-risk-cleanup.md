---
id: ICW-406
author: Copilot
key: ICW-406
title: Resolve low-risk SonarCloud findings without changing behavior
status: Done
type: Improvement
priority: P2
tags:
  - maintainability
  - sonarcloud
  - cleanup
dependsOn: []
related: []
links:
  - docs/sonarcloud/sonar-cloud-scan_12-6-26.txt
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.App/MainWindow.Views.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
created: 2026-12-06
updated: 2026-12-06
---

# ICW-406 - Resolve low-risk SonarCloud findings without changing behavior

## Summary

Resolve simple SonarCloud findings from the 2026-12-06 report. Preserve intentional numeric comparisons and collection snapshots.

## Scope

- `src/InfiniteCanvas.Core/CanvasUserSettings.cs`
- `src/InfiniteCanvas.App/MainWindow.Views.cs`
- `src/InfiniteCanvas.App/MainWindow.xaml.cs`
- `docs/sonarcloud/sonar-cloud-scan_12-6-26.txt`

## Acceptance Criteria

- Assign the preparation task outside the conditional expression.
- Make expected cancellation and disposal exits explicit.
- Remove only the unnecessary render-fanout array conversion.
- Preserve the shutdown snapshot because pane retirement removes dictionary entries.
- Keep exact equality for the legacy settings sentinel.
- Build and test the affected projects.

## Validation

- `dotnet build src/InfiniteCanvas.App -c Release`: passed with 0 warnings and 0 errors.
- `dotnet test InfiniteCanvasWPF.slnx -c Release`: 275 of 276 Core tests passed and all 76 Windows tests passed. One unrelated annotation source-text assertion failed.
- `pwsh -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`: passed, 294 task files validated and 6 legacy files skipped.
- `git diff --check`: passed.

## Notes

- The settings comparison matches a defined version 1 migration sentinel. A tolerance can change migration of nearby user values.
- `OnClosedAsync` snapshots pane keys before retirement. Retirement removes each key during enumeration.
- SonarCloud marks the render-fanout snapshot as unnecessary. The dispatcher owns pane registration and removal, so that path can enumerate keys directly.
- The failed test expects annotation wiring text in `MainWindow.xaml.cs`. This cleanup does not change annotation wiring.
- The remaining complexity and tile-contract findings are tracked in ICW-407 and ICW-408.

## Related Tasks

- ICW-407
- ICW-408
