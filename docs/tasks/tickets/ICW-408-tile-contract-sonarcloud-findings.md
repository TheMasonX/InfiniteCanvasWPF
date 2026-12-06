---
id: ICW-408
author: Copilot
key: ICW-408
title: Correct tile request validation and exception reporting
status: Proposed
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

Review the two SonarCloud findings on `BackgroundTileRequest`. The byte-length property currently throws for oversized descriptors and names a property as an argument.

## Scope

- `src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs`
- `src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs`
- `src/InfiniteCanvas.Rendering/EncodedImageTileSource.Windows.cs`
- `tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs`

## Acceptance Criteria

- Report oversized dimensions with a valid argument name and exception contract.
- Move validation out of a throwing property getter if the public contract requires a method.
- Preserve checked byte-length validation before allocation and reservation.
- Test boundary dimensions and exception details.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests -c Release`
- Result: Not started.

## Notes

- `ByteLength` is used by materialization, decoding, payload validation, and tests.
- Preserve the managed-array limit and checked arithmetic while changing the API.

## Related Tasks

- ICW-406
