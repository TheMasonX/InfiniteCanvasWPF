# Handoff: Rendering Performance and First Consumer Viewport MVP

Date: 2026-08-23
Status: In progress
Owner: Next implementation agent
Scope: First consumer viewport MVP and rendering-performance validation

## Objective

Make progress on the first consumer viewport MVP while keeping the work anchored to the latest audit synthesis and the current runtime evidence.

The immediate goal is narrow and practical:
- prove the first consumer can navigate, inspect, and render its required viewport areas and layer set
- collect the minimum performance evidence needed to guide the next focused optimization
- keep the work inside the existing architecture and the current contract boundaries

This handoff follows the latest audit synthesis, which split the risk into two lanes:
1. correctness and lifecycle proof for the host and materializer
2. rendering performance and first-consumer viewport MVP for the live inspection workflow

## Current State

The repository already contains the core correctness work and the host-side evidence gates:
- reset and same-key re-request behavior is covered in the materializer path
- disposed-worker cleanup and close-during-generation cancel paths are covered in the host and coordinator tests
- external host parity evidence is active under ICW-341
- the reusable control and frame boundaries are already in place under ICW-316 and ICW-340

The next stage is not a broad rewrite. It is a focused push toward the first consumer without expanding the architecture.

## Near-Term Goal

Use the next implementation pass to make measurable progress on these two problems:

### 1. First consumer viewport MVP

Define and prove the smallest viewport surface that a first consumer can use without depending on app-specific assumptions.

The near-term tasks are:
- confirm the first-host consumer matrix under ICW-337
- keep the viewport areas, fit state, and interaction modes bounded to the required inspection workflow
- verify the minimum layer set for the first host: raster, mapping, annotations, sparse imagery, tile grid, readout, and focus state
- prove point and region inspection through the neutral host and adapter fixtures under ICW-341 and ICW-343
- preserve the existing control and frame contracts while the first consumer exercises them

This work must remain aligned to the inventory already captured in the requirements registry and the external viewport audit synthesis.

### 2. Rendering performance

Measure the rendering path through the first consumer without claiming a production-ready speed result.

The near-term tasks are:
- keep the stage-level diagnostics path active under ICW-132 and ICW-133
- use one deterministic benchmark or runtime probe for the first consumer workflow
- prioritize the large render costs already identified in the current evidence: tile generation, mip selection, materialization, raster draw, and annotation overlay work
- avoid performance work that is not tied to a concrete first-consumer scenario or a measured bottleneck

The benchmark question is narrow: what is the cost of the first consumer’s viewport path, and which stage has the highest leverage for the next change?

## Execution Constraints

Keep the work inside these boundaries:
- no second renderer or parallel production host abstraction
- no broad plugin framework or general interaction platform
- no new abstraction unless a test proves the current seam blocks the first consumer
- no broad Gray8 transfer or source-unit redesign before the first consumer approves the mapping contract
- no large documentation churn outside the task and handoff updates that directly support this slice

## Required Evidence

The next pass should produce evidence for both the viewport MVP and the render-cost profile.

### Evidence gate for the first consumer
- first-host matrix approved under ICW-337
- viewport fit and navigation behaviors covered by the neutral host fixture
- material and annotation adapters used without app-specific references
- point and region inspection behavior is stable under the neutral host
- lifecycle and shutdown proof remains green under ICW-029 and ICW-341

### Evidence gate for rendering performance
- a focused benchmark or runtime capture for the first consumer path
- stage-only measurement for tile generation, mip selection, draw, and overlay stages
- one concrete bottleneck identified with supporting data
- next optimization candidate chosen from the measured stage, not from a broad assumption

## Recommended Sequence

1. Confirm the first consumer matrix and minimum layer set.
2. Run the first consumer neutral-host check against the current viewport contract.
3. Capture the stage-level benchmark output for the active viewport path.
4. Pick the highest-leverage render stage from the evidence.
5. Implement only the minimal optimization or fix needed for that stage.
6. Re-run the relevant first-consumer validation and benchmark slice.

## Work Priorities

### Priority 1
- ICW-337: first-host compatibility matrix and first consumer requirement check
- ICW-341: host parity and runtime stress for the first consumer
- ICW-343: adapter fixtures and neutral external source behavior

### Priority 2
- ICW-132 and ICW-133: stage diagnostics and benchmark activation for the active viewport path
- ICW-129: noise seam and background correctness contact with the render pipeline
- ICW-076: source-agnostic materializer and mip behavior as needed for the first consumer

### Priority 3
- isolated rendering-performance tuning only after the first consumer path is proven and measured

## Completion Criteria

The next slice is ready to close when all of the following are true:
- the first consumer matrix is captured and matches the live viewport contract
- the neutral host can exercise the required viewport areas and visible feature layers
- one focused render-cost proof exists for the first consumer path
- a single clear bottleneck is identified and justified by evidence
- the next optimization step is specific and bounded
- no broad architecture expansion is introduced in this pass

## Validation Commands

Run the smallest relevant checks from the repository root:

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release
pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks
```

If a benchmark is part of the slice, run the relevant BenchmarkDotNet target and keep its output in the existing artifacts folders.

## Required Records

Update the live task records with whichever items this pass proves or leaves unresolved:
- ICW-337
- ICW-341
- ICW-343
- ICW-076
- ICW-132
- ICW-133
- docs/tasks/active-tasks.md
- docs/tasks/task-tracker.md

Do not claim the viewport MVP is complete from source inspection alone. The evidence must be tied to the actual first-consumer path and the staged benchmark output.

## Review Update, 2026-08-23

The first neutral-host matrix test now covers viewport sizing, scene bounds, raster visibility, ordered layer state, and point selection.
The focused test passes, but the full Windows suite has one unrelated failure in `GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden`.

The broader target-consumer matrix names mapping, rulers, and a plot or profile surface.
The current `CanvasLayerKind` contract does not model those surfaces.
Keep them as explicit open requirements until the first consumer assigns them to the host or frame contract.

This slice does not prove adapter isolation, material overlap ordering, lifecycle stress, or stage-level performance evidence.

## Continuation Instructions, 2026-08-23

Start from the focused consumer-host result.

1. Preserve the passing matrix test in `CanvasControlConsumerHostTests`.
	Treat it as partial evidence for viewport sizing, scene bounds, raster visibility, ordered layers, and point selection.
2. Investigate `GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden` in isolation.
	Determine whether the failure belongs to the current ICW-360 layer contract or is a stale test expectation.
	Do not weaken the consumer-host matrix to make the full Windows suite pass.
3. Add the next neutral adapter fixture under ICW-343.
	Cover arbitrary material bounds, reversed input order, priority ordering, equal-priority tile-ID ordering, and source-session separation.
	Keep sample types and camera geometry outside reusable contracts.
4. Extend the host evidence under ICW-341 only after the adapter fixture has a focused contract test.
	Add bounded lifecycle evidence for close during active generation and record active work, reservations, callbacks, frame identity, and cleanup state.
5. Add one deterministic first-consumer performance probe under ICW-132 and ICW-133.
	Activate stage diagnostics explicitly, measure tile generation, mip selection, materialization, raster draw, and annotation overlay work, and archive the result.
6. Select one optimization target from the measured stage.
	Do not change Gray8 transfer, source units, layer architecture, or mip layout without a measured bottleneck and a matching regression test.

## Handoff Validation State

- `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~CanvasControlConsumerHostTests`: 21/21 passed, including selected outline behavior.
- `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`: 47/48 passed. One failure remains in `GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden`.
- `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`: 247 task files validated, 5 legacy files skipped.

Do not mark ICW-337, ICW-341, ICW-343, ICW-132, or ICW-133 complete from this state.
The next handoff update must include the adapter result, the isolated Windows failure disposition, and the staged performance artifact or its blocker.

## Peer Review Update, 2026-08-23

The ICW-356 review added STA consumer-host behavior coverage.

- The selected outline matches the projected annotation width and height.
- The selected visual uses `int.MaxValue` for its canvas z-index.
- Equivalent frame publication retains the selected visual and its animation.
- Nearby annotation reordering keeps the selected visual above the nearby visual.
- Deselecting or removing the item clears the animation state.

The focused consumer-host suite passes 21/21. The production retained overlay path required no change because the behavioral checks pass against the current implementation.

The ICW-358 filename identity conflict is resolved. The maximum severity ticket now uses the filename `ICW-363-maximum-label-severity-filter.md`, matching its frontmatter and active-task key.

Adapter isolation, bounded close-during-generation evidence, and staged first-consumer performance evidence remain open. ICW-337, ICW-341, ICW-343, ICW-132, and ICW-133 remain In Progress or Proposed as recorded in the trackers.

## Continuation Update, 2026-08-23

The first adapter implementation slice is complete, but ICW-343 remains open.

- `BackgroundTileDescriptor` now carries finite source-neutral `Priority` metadata.
- `SampleImageTile` carries the priority into its background request.
- Raster composition orders tiles back to front by priority, tile ID, and source ID.
- Higher-priority overlapping tiles therefore write after lower-priority tiles.
- Focused contract coverage proves priority ordering, reversed input independence, source-session separation, and invalid priority rejection.
- Focused Windows coverage proves the higher-priority overlapping tile remains visible.

The isolated Windows failure was a stale test expectation.
`GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden` now disables both independent image modes.
The complete Windows suite passes after this correction.

Validation evidence:

- `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~BackgroundTileCompositionOrderTests`: 3/3 passed.
- `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore`: 49/49 passed.
- `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`: 247 task files validated, 5 legacy files skipped.
- `git diff --check`: passed.

The current tracker validation rerun is blocked by an unrelated duplicate `ICW-358` identity.
The duplicate appears in `ICW-358-box-bounds-match-circle-bounds.md` and `ICW-358-maximum-label-severity-filter.md`.
Resolve that identity before the next tracker validation pass.

ICW-355 and ICW-356 are complete in the current task records.
ICW-337, ICW-341, ICW-343, ICW-132, and ICW-133 remain open.
Heterogeneous annotation adapters, close-during-generation lifecycle evidence, and the deterministic staged performance probe remain unimplemented.

## Next Agent Action

Add one neutral annotation adapter fixture for defect, marker, and region inputs.
Keep domain objects, camera geometry, and sample generation outside reusable contracts.
Then add bounded close-during-generation evidence before activating the first-consumer staged performance probe.
