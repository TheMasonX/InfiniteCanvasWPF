---
id: ICW-364
author: Copilot
key: ICW-364
title: Feature flag native-pixel blending for moire visual tests
status: In Progress
type: Bug
priority: P1
tags:
  - rendering
  - image-quality
  - moire
dependsOn: []
related:
  - ICW-325
  - ICW-357
links:
  - src/InfiniteCanvas.Rendering/ZeroCopyBitmapFactory.Windows.cs
  - src/InfiniteCanvas.App/MainWindow.xaml
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - tests/InfiniteCanvas.Windows.Tests/ZeroCopyBitmapFactoryTests.cs
  - README.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-12-02
updated: 2026-12-02
---

# ICW-364 - Feature flag native-pixel blending for moire visual tests

## Summary

The moire pattern predates the recent renderer change. That change blends adjacent native pixels below 1x zoom. The app checkbox selects that blend or point sampling. User screenshots from 2026-12-02 show dense horizontal color stripes. The user reports that blending may make the pattern worse.

## Scope

- Add a side-panel checkbox that selects adjacent native-pixel blending during zoomed-out rendering.
- Preserve the prior sampling path so visual tests can compare both modes.
- Exercise slow subpixel scrolling, anisotropic zoom, and mip transitions with the same scene and camera path.
- Preserve visible edge detail while measuring moire and frame-to-frame shimmer.

## Acceptance Criteria

- The side-panel checkbox selects the adjacent native-pixel blend path or the prior point-sampling path.
- `MinifiedNativeStripesBlendDuringSubpixelPan` verifies smooth intensity changes after a one-eighth screen-pixel pan when blending is enabled.
- Matched Windows captures compare both modes during anisotropic zoom and mip transitions.
- Keep the blend path experimental until matched captures show that it improves the moire pattern.
- The visual review records moire, shimmer, and edge detail for each mode.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj -c Release --no-restore --filter "FullyQualifiedName~ZeroCopyBitmapFactoryTests"` and `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj -c Release --no-restore`.
- Result: Windows renderer tests pass 23/23. The App Release build passes with 0 warnings and 0 errors. The side-panel checkbox selects both paths. Matched visual comparison remains pending.

## Notes

- `ZeroCopyBitmapFactory.Windows.cs` enables bilinear sampling for native pixels when either camera scale is below one.
- The checkbox defaults to enabled and does not change saved user settings.
- The stripe test checks intensity smoothness. It does not prove that the user's full scene looks better.
- The newest local application logs contain aggregate frame timing, not image quality measurements.
- Existing benchmark artifacts do not compare rendered image appearance.
- Record the app revision, camera scale, mip level, and capture path with each comparison.
- The environment denies access to `pwsh.exe`. Windows PowerShell blocks the tracker script under the current execution policy.

## Related Tasks

- ICW-325
- ICW-357

