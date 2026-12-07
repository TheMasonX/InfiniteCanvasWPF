---
id: ICW-408
author: Copilot
key: ICW-408
title: Correct tile request validation and exception reporting
status: Done
type: Improvement
priority: P2
tags:
  - rendering
  - contracts
  - sonarcloud
dependsOn: []
related:
  - ICW-406
links:
  - docs/sonarcloud/sonar-cloud-scan_12-6-26.txt
  - src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs
  - tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs
created: 2026-12-06
updated: 2026-12-06
---

# ICW-408 - Correct tile request validation and exception reporting

## Summary

Resolve the two SonarCloud findings on `BackgroundTileRequest`. Its byte-length validation now uses a method and a valid unnamed range exception.

## Scope

- `src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs`
- `src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs`
- `src/InfiniteCanvas.Rendering/EncodedImageTileSource.Windows.cs`
- `tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs`

## Acceptance Criteria

- Report oversized dimensions without naming a non-argument property.
- Move validation out of a throwing property getter.
- Preserve checked byte-length validation before allocation and reservation.
- Test boundary dimensions and exception details.

## Validation

- `dotnet test tests/InfiniteCanvas.Tests -c Release --filter "FullyQualifiedName~BackgroundTileMaterializerTests|FullyQualifiedName~TileWorkCoordinatorTests"`: passed, 73 tests.
- `dotnet build src/InfiniteCanvas.App -c Release`: passed with 0 warnings and 0 errors.
- `git diff --check`: passed.

## Notes

- `GetByteLength()` preserves the managed-array limit and checked arithmetic.
- The oversized-payload test verifies that the exception has no invalid parameter name.

## Related Tasks

- ICW-406
