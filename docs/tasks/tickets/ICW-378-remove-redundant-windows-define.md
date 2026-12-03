---
id: ICW-378-remove-redundant-windows-define
author: Copilot
key: ICW-378
title: Remove the redundant Windows platform define
status: Done
type: Improvement
priority: P3
tags:
  - build
  - windows
  - cleanup
dependsOn: []
related: []
links:
  - src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj
created: 2026-12-02
updated: 2026-12-02
---

# Remove the redundant Windows platform define

## Summary

The project adds `WINDOWS` only for Debug builds.
The .NET SDK generates platform constants from the target framework.

## Scope

- Remove the configuration-specific `WINDOWS` override.
- Verify Debug and Release Windows target builds.
- Verify a downstream Windows test project compiles against the rendering assembly.

## Acceptance Criteria

- The project has no redundant configuration-specific platform define.
- Debug and Release builds compile the Windows target.
- The Windows test project compiles and its focused renderer tests pass.

## Validation

- `dotnet build src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj --configuration Debug --no-restore`
- `dotnet build src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj --configuration Release --no-restore`
- `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~ZeroCopyBitmapFactoryTests`
- Result: Rendering Debug and Release builds pass with 0 warnings and 0 errors. The downstream Windows test project compiles and the focused renderer suite passes 23/23.
