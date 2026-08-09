# ADR-0008: External Material and Annotation Adapters

- Status: Proposed
- Date: 2026-08-08

## Context

The reusable canvas has source-neutral tile requests and cache keys.
The active application still uses sample tile types and sample annotation types.
The raster compositor accepts `SampleImageTile` and `SampleAnnotation` directly.
The sample generator also owns tile placement and random annotation creation.

External sources can provide tiles from several cameras with arbitrary world offsets and fields of view.
The source adapter translates that geometry into tile bounds and tile priority.
The canvas does not model cameras, columns, beams, or fields of view.
The external host also owns its annotation objects and display settings.
The host can provide defects, markers, regions, and other domain types.

## Decision

1. Keep background tile requests and payloads source-neutral.
2. Allow tile descriptors to carry arbitrary world bounds and a `Priority` value.
3. Draw a tile with higher `Priority` on top of a tile with lower `Priority`.
4. Resolve equal-priority overlaps by drawing the tile with the higher tile ID on top.
5. Keep overlap resolution independent from input list order.
6. Keep camera geometry and camera-specific validation inside the source adapter.
7. Accept annotation data through a host adapter.
8. Keep annotation contracts independent from external domain object types.
9. Let the annotation adapter provide identity, bounds, kind, draw order, display settings, and optional tooltip or image data.
10. Keep sample generation and random data in an application or test fixture boundary.
11. Keep deterministic seeds and sample adapters for regression tests.
12. Supply label modes and label priority through the host provider set. Do not define sample label modes or formatting in the reusable canvas.

The exact record and interface names remain implementation work under ICW-343.
The first implementation must preserve the requirements in the registry.

## Consequences

- External tile sources can describe arbitrary scanner geometry without exposing it to the canvas.
- The raster path can resolve any tile overlap through `Priority` and the tile ID tie breaker.
- External hosts can adapt several annotation types without changing Core contracts for each type.
- Reusable rendering assemblies no longer need sample generation ownership.
- Tests retain deterministic sample coverage through an explicit fixture adapter.
- The layer plan must carry overlap and annotation revisions with the accepted frame.

## Validation

- Add a multi-column overlap test with arbitrary world offsets and source-provided priorities.
- Verify that higher priority draws on top independent of input order.
- Verify that equal priority draws the higher tile ID on top.
- Render two equal tile IDs with distinct source identity and priority metadata.
- Host defects, markers, and regions through one neutral annotation adapter.
- Run the Core tests, Windows tests, App build, and task tracker validator.

## Related Work

- ICW-076
- ICW-314
- ICW-337
- ICW-339
- ICW-340
- ICW-341
- ICW-343