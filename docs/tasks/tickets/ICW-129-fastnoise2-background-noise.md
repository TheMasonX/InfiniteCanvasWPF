---
id: ICW-129
key: ICW-129
title: Keep FastNoise2 background noise continuous across tile seams
status: In Progress
type: Improvement
priority: P1
tags:
  - rendering
  - noise
  - fastnoise2
  - sampling
related:
  - ICW-324
created: 2026-07-26
updated: 2026-08-10
---

# Keep FastNoise2 background noise continuous across tile seams

Keep the FastNoise2 background field continuous across every adjacent tile and requested mip.
The user reports gaps at tile seams. ICW-129 owns the correction and its proof.

## Prior Completion Note (2026-08-10)

ICW-324 resolved the requirement in favor of spatially continuous demo background material. The earlier closure did not include a discriminating adjacent-payload test. The observed seam gaps invalidate that closure claim. ICW-324 remains the completed reconciliation record. ICW-129 now owns the implementation and validation work.

## Execution Plan
- ICW-001: Capture the migration requirement and register the work in the task tracker.
- ICW-002: Add the FastNoise2 C# binding source and native DLL to the rendering/runtime project graph with output-copy settings.
- ICW-003: Add a regression test proving that tile generation uses worldspace offsets and remains deterministic for the same global seed.
- ICW-004: Replace the custom FBM path in SampleImageGenerator with FastNoise2 grid generation using tile worldspace origin offsets.
- ICW-005: Run focused tests and a Release build, then record the evidence in the tracker.

## Scope
- Integrate the FastNoise2 bindings from the submodule into the rendering/runtime build.
- Ensure the native FastNoise.dll is copied to runtime output directories.
- Generate per-tile noise from worldspace X/Y coordinates instead of local tile pixel coordinates.
- Preserve deterministic tile detail generation across repeated runs for a fixed seed.
- Preserve spatial continuity across adjacent world-space tile boundaries.
- For a fixed noise configuration, derive the background field from one scene noise seed and world position only. Do not use tile ID, local pixel position, tile ordinal, request order, or a per-tile seed as a background noise input.
- Keep per-tile seeds only for annotations, circles, and labels. These details are outside the background noise field.
- Generate native and mip payloads from the same world-space field. Mip selection changes sample spacing only. It must not change the field seed or restart local coordinates.
- Add exact horizontal and vertical seam tests. Generate a 2-by-2 scene with circles and labels disabled, then compare each tile payload with the matching region of one wider world-space reference payload. Test mip zero and at least one reduced mip.
- The seam test must fail for tile-local coordinates or a per-tile background seed. Do not use a visual inspection, a tolerance, a sleep, or a timing-dependent assertion.
- Preserve ICW-050 isolated deterministic streams for annotations and details.

## Validation
- Run: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --filter SampleImageGeneratorTests`
- Run: `dotnet build src/InfiniteCanvas.App/InfiniteCanvas.App.csproj --configuration Release`
- Prior result: 24/24 `SampleImageGeneratorTests` passed; the Release App build succeeded with 12 existing FastNoise2 binding warnings.
- Current evidence: the 2026-08-10 focused background-tile tests passed 16/16. They do not prove adjacent-payload continuity, and the user reports visible seams. Do not close this task until the new horizontal and vertical reference-payload tests pass.
- Runtime finding, 2026-08-10: payload continuity passed, but mip bilinear interpolation clamped each tile at its own edge. This created visible steps during runtime composition.
- Runtime correction: same-level resident mip edge samples now read from an adjacent visible tile when available. Isolated tiles retain the prior clamped interpolation behavior.
- Regression: `ZeroCopyBitmapFactoryTests.GenerateFrozenBitmap_ComposesAdjacentMipPayloadsLikeOneWidePayload` compares tiled composition with one equivalent wide payload.
- Generator finding, 2026-08-10: `GenUniformGrid2D` produced stable tile-sized changes when each tile supplied a separate grid origin. The output was not safe as the sole world-position field evaluator for this runtime path.
- Generator correction: use `GenPositionArray2D` with explicit local offsets plus transformed world origin and mip spacing. `NoiseSettings.Scale` maps both origin and spacing. Position arrays use bounded row batches. Mip levels remain independent and retain their existing dimensions and selection policy.
- Regression: `SampleImageGeneratorTests.GenerateSet_HighAmplitudeBordersMatchTheContinuousWorldspaceField` checks all pixels against same-origin references and compares representative horizontal and vertical border deltas with interior deltas.
- Current blocker: the attached viewport still needs verification against a freshly built application executable.

## Agent Guidance

Start at `SampleImageGenerator.GenerateSet` and `GenerateNoisePixelsCore`.
Keep the noise field separate from deterministic tile details. A narrow fix must not change annotation placement, circle placement, label rendering, cache identity, or mip dimensions.

Use a fixed nonzero noise configuration in the new test. Disable circles and labels so the assertion isolates the background field. Compare exact Gray8 payload bytes at matching world coordinates. A test that compares only repeated generation of one tile does not detect a seam defect.

Run the focused generator test group first. Then run the Core Release suite and the Release App build. Record the exact test names and the first failing seam coordinate if the reference comparison fails.

