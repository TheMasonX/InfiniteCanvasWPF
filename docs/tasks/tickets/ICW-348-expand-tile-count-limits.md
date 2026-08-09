---
id: ICW-348-expand-tile-count-limits
key: ICW-348
title: Expand generated tile count limits
status: Done
type: Improvement
priority: P1
tags:
  - icw
  - tile-generation
  - settings
dependsOn: []
related:
  - ICW-344
links:
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.App/MainWindow.xaml
  - tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs
  - tests/InfiniteCanvas.Tests/SampleImageGeneratorTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-08
updated: 2026-08-08
---

# ICW-348 Expand Generated Tile Count Limits

## Summary

- Raise the maximum tile count Y from 4,096 to 32,768.
- Raise the maximum generated tile count from 24,576 to 131,072.
- Preserve the tile count X limit of 32 and the default tile dimensions.

## Scope

- Update the canonical settings constants.
- Update the Tiles Y control maximum.
- Update settings and generator boundary tests.
- Update the functional requirements registry and task records.

## Acceptance Criteria

- The maximum valid tile count Y is exactly 32,768.
- A tile count Y of 32,769 is rejected by settings and runtime validation.
- The maximum valid generated tile count is exactly 131,072.
- A generated tile count of 131,073 is rejected by settings and runtime validation.
- Four columns and 32,768 rows pass the total count check.
- Five columns and 32,768 rows fail the total count check.
- The default tile dimensions remain 8,192 by 4,096 pixels.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CanvasUserSettingsTests|FullyQualifiedName~SampleImageGeneratorTests"`; `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: Focused Core tests pass 41/41. App Release build passes with zero warnings and errors. Task tracker validation passes with 238 task files checked. Diagnostics report no errors, and whitespace validation passes.

## Findings

- `CanvasUserSettings` is the canonical source for axis and total tile limits.
- The Tiles Y control had a separate 4,096 maximum and now follows the expanded contract.
- The minimum sparse tile pixel setting retains its independent 4,096 maximum.

## Next Step

- Keep the axis and total count bounds aligned when future scene controls or generator entry points change.

## Related Tasks

- ICW-344 defines the original configurable tile count and pixel size contract.