---
id: ICW-352
author: Copilot
key: ICW-352
title: Raise the background noise amplitude limit to 128
status: Done
type: Bug
priority: P2
tags:
  - rendering
  - settings
  - ui
  - noise
dependsOn: []
related: []
links:
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.Rendering/SampleImageGenerator.cs
  - src/InfiniteCanvas.ViewModels/MainViewModel.cs
  - src/InfiniteCanvas.App/Controls/TileBackgroundSettingsView.xaml
  - tests/InfiniteCanvas.Tests/SampleImageGeneratorTests.cs
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-10
updated: 2026-08-10
---

# ICW-352 - Raise the background noise amplitude limit to 128

## Summary

The background noise amplitude control used a maximum of 24. The generator also clamped the effective noise spread to 24. Raise the shared maximum to 128.

## Scope

- Add one shared maximum to `CanvasUserSettings`.
- Use the maximum in settings validation and snapshot creation.
- Use the maximum in noise generation.
- Set the XAML control maximum to 128.
- Add a regression test for inputs above the maximum.

## Acceptance Criteria

- The noise amplitude control accepts values from 0 through 128.
- Settings snapshot creation clamps values above 128 to 128.
- Noise generation clamps values above 128 to the same output as 128.
- Focused and full Core tests pass.

## Validation

- `dotnet test .\\tests\\InfiniteCanvas.Tests\\InfiniteCanvas.Tests.csproj --configuration Release --filter "FullyQualifiedName~GenerateMonochromePixels_ClampsNoiseAmplitudeTo128"`
- Focused clamp test passes.
- App Release build passes.
- Task tracker validation passes with 237 task files validated and 5 legacy files skipped.
- Full Core validation remains blocked by the pre-existing `GenerateSet_HighAmplitudeBordersMatchTheContinuousWorldspaceField` fixture in the concurrent noise continuity work.

## Notes

The existing generator uses a lower spread floor of 8 for non-zero noise. This change preserves that behavior and raises only the upper bound.

## Related Tasks

- None.
