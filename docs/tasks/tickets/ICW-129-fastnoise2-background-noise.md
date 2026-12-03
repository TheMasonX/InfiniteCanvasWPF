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
links:
  - .github/workflows/ci.yml
  - scripts/Install-FastNoiseNative.ps1
  - src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj
created: 2026-07-26
updated: 2026-12-03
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
- Provision a pinned FastNoise2 Win64 MSVC release before CI restores and builds the solution.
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
- CI run 47028933279 at `af021eda3780d178955c9b8cc974c80c9c811bf0` fails because `inc/FastNoise2/bin/FastNoise.dll` is missing.
- Recursive checkout supplies the managed bindings but does not supply the native DLL.
- Keep native-library provisioning under this task. ICW-335 remains limited to managed submodule checkout.
- The pinned bindings submodule contains `CSharp/test/FastNoise.dll`, but it differs from the local DLL at the expected path. Verify API and runtime compatibility before using it as a build input.
- The expected-path local DLL matches the FastNoise2 v1.1.1 Win64 MSVC release DLL, SHA-256 `C78A2D6BF0BC774E97B6ECEEC8BC299B1F67F3372D21756EBD766E9A40796F1D`.
- The release archive SHA-256 is `E6513CA17AAABC1F78DC32C0EAF7628C7B55B303145127808F7C51D9088C53D9`. `scripts/Install-FastNoiseNative.ps1` verifies both hashes and installs the DLL without overwriting an unexpected existing file.
- GitHub Actions invokes the installer before restore and build. This uses the pinned upstream release instead of committing another copy of the binary.

## CI Native Library Provisioning, 2026-12-02

The workflow downloads FastNoise2 v1.1.1 Win64 MSVC from the upstream release.
The installer verifies the release archive and the extracted DLL before it writes the expected project path.
The local expected-path DLL has the same SHA-256 as the release DLL.
The repository does not duplicate this third-party binary.

Validation:

- The installer downloads, verifies, and installs to an isolated temporary destination.
- The Release solution build passes with zero warnings and zero errors.
- Core tests pass 247/247.
- Windows tests pass 59/59.
- The Release benchmark build passes with zero warnings and zero errors.
- The task validator passes 264 files and skips 5 legacy files.
- The workflow YAML and installer commands pass local structural checks.
- `git diff --check` passes.

The local build uses a DLL whose hash matches the verified release artifact.
GitHub Actions has not run on this worktree.
The existing noise-continuity work and fresh-application viewport check remain open.

## Remote CI Run, 2026-12-03

Run 47041959945 at `d49c89ecda458b207f1da320dc5928f515e31ae6` passed native-library provisioning, restore, solution build, Core tests, Windows tests, and benchmark build.
The quality-gates job failed only because lines 3 through 6 of the external production-readiness audit had trailing spaces.
The local worktree now removes those spaces.
Run CI again after this correction reaches GitHub.

## Agent Guidance

Start at `SampleImageGenerator.GenerateSet` and `GenerateNoisePixelsCore`.
Keep the noise field separate from deterministic tile details. A narrow fix must not change annotation placement, circle placement, label rendering, cache identity, or mip dimensions.

Use a fixed nonzero noise configuration in the new test. Disable circles and labels so the assertion isolates the background field. Compare exact Gray8 payload bytes at matching world coordinates. A test that compares only repeated generation of one tile does not detect a seam defect.

Run the focused generator test group first. Then run the Core Release suite and the Release App build. Record the exact test names and the first failing seam coordinate if the reference comparison fails.

## Audit Synthesis Update, 2026-12-02

The failed CI run reaches restore, then fails the solution build for both Rendering target frameworks.
The workflow has no native DLL provisioning step. Add a pinned native build or artifact source before the build.
Validate runtime output placement, then run all build, test, benchmark, tracker, and whitespace steps.


## Sprint verification, 2026-12-03

Exact 2-by-2 world-space comparison passed across both axes at mip 0 and mip 1. Fresh Release demo showed textured material while following the live end. See [sprint evidence](../../handoffs/2026-12-03-next-sprint-proof-first.md#local-sprint-execution-2026-12-03).
