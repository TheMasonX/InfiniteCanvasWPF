---
id: ICW-407
author: Copilot
key: ICW-407
title: Reduce complexity in SonarCloud findings on main
status: Proposed
type: Improvement
priority: P2
tags:
  - maintainability
  - sonarcloud
  - refactoring
dependsOn: []
related:
  - ICW-406
links:
  - docs/sonarcloud/sonar-cloud-scan_12-6-26.txt
  - src/InfiniteCanvas.App/MainWindow.Views.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs
  - src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs
created: 2026-12-06
updated: 2026-12-06
---

# ICW-407 - Reduce complexity in SonarCloud findings on main

## Summary

Refactor the 19 methods and functions that exceed the SonarCloud cognitive-complexity threshold on main. Preserve behavior and improve focused test coverage where needed.

## Scope

- 17 C# methods across App, Controls, Core, Rendering, and the FastNoise2 submodule.
- 2 PowerShell functions in `scripts/Validate-TaskTracker.ps1`.

## Acceptance Criteria

- Reduce each owned flagged method to a cognitive-complexity score of 15 or less.
- Record upstream-owned findings without editing the submodule.
- Preserve existing app, annotation, and tile-materialization behavior.
- Add focused tests for any changed behavior boundaries.
- Pass the affected project builds and test suites.

## Validation

- Command: `dotnet build InfiniteCanvasWPF.slnx -c Release`
- Command: `dotnet test InfiniteCanvasWPF.slnx -c Release --no-build`
- Result: Not started.

## Notes

- Main reports 17 C# and 2 PowerShell complexity findings. The pull request list has a smaller overlapping subset.
- Use the issue listing for exact locations. Line numbers can change after cleanup.
- Keep extraction local. Do not introduce new abstractions unless a method boundary requires them.
- ICW-411 tracks the full main-branch issue set.

## Related Tasks

- ICW-406
