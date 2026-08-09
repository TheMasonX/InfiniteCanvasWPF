---
id: ICW-348-expand-tile-count-limits
key: ICW-348
title: Restore generated tile count limits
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
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - src/InfiniteCanvas.Controls/CanvasControl.xaml.cs
  - src/InfiniteCanvas.Core/ICanvasProviderSet.cs
  - src/InfiniteCanvas.Rendering/AnnotationLabelProvider.cs
  - src/InfiniteCanvas.Rendering/AnnotationLabelSelector.cs
  - tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs
  - tests/InfiniteCanvas.Tests/AnnotationLabelSelectorTests.cs
  - tests/InfiniteCanvas.Tests/SampleImageGeneratorTests.cs
  - tests/InfiniteCanvas.Tests/TileGenerationSettingsWiringTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-08
updated: 2026-08-08
---

# ICW-348 Restore Generated Tile Count Limits

## Summary

- Raise the maximum tile count Y from 4,096 to 65,536.
- Raise the maximum generated tile count from 24,576 to 131,072.
- Inject the host-owned annotation label provider set through the canvas boundary.
- Support Class, Symbol, Tile ID, Left, Top, and Left, Top label modes.
- Preserve the tile count X limit of 32 and the default tile dimensions.

## Scope

- Update the canonical settings constants.
- Update the Tiles Y control maximum.
- Update settings and generator boundary tests.
- Update the functional requirements registry and task records.
- Preserve borderless Consolas labels with a translucent background and light shadow.

## Acceptance Criteria

- The maximum valid tile count Y is exactly 65,536.
- A tile count Y of 65,537 is rejected by settings and runtime validation.
- The maximum valid generated tile count is exactly 131,072.
- A generated tile count of 131,073 is rejected by settings and runtime validation.
- Two columns and 65,536 rows pass the total count check.
- Three columns and 65,536 rows fail the total count check.
- The default tile dimensions remain 8,192 by 4,096 pixels.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~CanvasUserSettingsTests|FullyQualifiedName~SampleImageGeneratorTests"`; `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: Core tests pass 228/228. Windows tests pass 39/39. The App Release build passes. Task tracker validation reports 239 task files and skips 5 legacy files. Whitespace validation passes.

## Findings

- `CanvasUserSettings` is the canonical source for axis and total tile limits.
- The Tiles Y control had a separate 4,096 maximum and now follows the expanded contract.
- The minimum sparse tile pixel setting retains its independent 4,096 maximum.

## Next Step

- Keep the provider boundary aligned while ICW-349 extracts the remaining demo-owned canvas surfaces.

## Related Tasks

- ICW-344 defines the original configurable tile count and pixel size contract.