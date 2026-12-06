---
id: ICW-407
author: Copilot
key: ICW-407
title: Reduce complexity in SonarCloud-flagged methods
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

# ICW-407 - Reduce complexity in SonarCloud-flagged methods

## Summary

Refactor the five methods that exceed the SonarCloud cognitive-complexity threshold. Preserve current behavior and improve local test coverage where needed.

## Scope

- `src/InfiniteCanvas.App/MainWindow.Views.cs`, complexity 17.
- `src/InfiniteCanvas.App/MainWindow.xaml.cs`, complexity 45.
- `src/InfiniteCanvas.Controls/CanvasControl.Annotations.cs`, complexity 21 and 38.
- `src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs`, complexity 20.

## Acceptance Criteria

- Reduce each flagged method to a cognitive-complexity score of 15 or less.
- Preserve existing app, annotation, and tile-materialization behavior.
- Add focused tests for any changed behavior boundaries.
- Pass the affected project builds and test suites.

## Validation

- Command: `dotnet build InfiniteCanvasWPF.slnx -c Release`
- Command: `dotnet test InfiniteCanvasWPF.slnx -c Release --no-build`
- Result: Not started.

## Notes

- Use the SonarCloud report for exact issue locations. Line numbers can change after the low-risk cleanup.
- Keep extraction local. Do not introduce new abstractions unless a method boundary requires them.

## Related Tasks

- ICW-406
