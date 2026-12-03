# Viewport MVP, Multi-Viewport, and Agentic Readiness Audit

**Report ID (SHA-256 scope identity):** `b77256e83581777a3b9192ad000cdc688469ccbd3a4db64dc310c570a19739f5`  
**Repository:** `TheMasonX/InfiniteCanvasWPF`  
**Branch:** `main`  
**Fixed point:** `9737722772af04f98a03ddc7107b68e6f81e9f95`  
**Audit time:** 2026-12-02 22:37 America/Chicago  
**Review type:** Product-boundary review, source audit, backlog reconciliation, test/CI and agentic-development review

## 1. Executive summary

The user decision is clear: rulers, plots, profiles, display-mapping presets, and similar inspection tools are optional add-ons. They must work with the shared viewport control, but the base control must not require them. The application must be able to host several viewports over one inspection session, with independent camera, area, interaction, and display choices.

The repository has a useful reusable-control foundation. `CanvasControl` owns a camera, navigation input, item selection, annotation visuals, and a persistent frame shell. `CanvasFrame` carries a raster, visible items, a viewport rectangle, and semantic revisions. A consumer-host test proves that another WPF host can construct the control and publish a frame.

That evidence proves a reusable control instance, not a multi-viewport inspection system. The current sample host owns one `CanvasControl`, one materializer, one coordinator, one cache budget, and one viewport interest set. `TileWorkCoordinator` stores only one current `ViewportInterestSet`. A second viewport cannot safely publish its interest to the same coordinator without replacing the first viewport's interest.

The central MVP gap is therefore not the absence of rulers or plots. It is the absence of a shared, immutable frame context and a session-level multi-viewport scheduling contract. Optional extensions need the same accepted frame context as the raster, annotations, hit testing, and readout. A close-up viewport must also be able to observe the overview viewport's selected region without reaching into its private control state.

The previous agent's scorecard overstates the current core feature coverage. The layer plan names eight layer categories, but it is metadata, not proof that all eight have a generic material implementation. Tile-grid composition remains host-owned. Sparse imagery and materialization remain Rendering/host responsibilities. Pixel readout has a host contract, but its current value model is Gray8-specific. A neutral layer name is not a completed feature.

Agentic development has strong foundations: repository-specific agent guidance, audit and profiling skills, a task tracker, focused NUnit tests, Windows STA tests, and BenchmarkDotNet suites. The main speed and integrity problems are that CI currently stops at the build, some architecture tests inspect source text rather than behavior or compiled boundaries, concurrency tests use fixed sleeps, and tracker validation does not enforce all cross-document relationships.

**Readiness conclusion:** the project can host one externally supplied viewport frame. It is not yet proven ready for two or more viewports sharing one live material session. Confidence in this conclusion is 97%.

## 2. Product decision and ownership boundary

### 2.1 Accepted product direction

Treat each `CanvasControl` as one independent view over a shared inspection session. The shared control codebase owns neutral viewport behavior. The host owns material meaning, acquisition, calibration, and domain workflows. Optional add-ons attach to a selected control instance and remain absent from other instances unless the host adds them.

| Capability | Ownership | MVP rule |
|---|---|---|
| Pan, zoom, viewport camera, scrollbars, pointer mapping | Base `InfiniteCanvas.Controls` | Per control instance. No shared camera state by default. |
| Generic frame, world/view transforms, viewport dimensions, device scale, frame identity | Core frame contract consumed by Controls and Rendering | One immutable accepted snapshot for each published frame. |
| Scene, tile source, spatial index, live ingestion, cache, material work scheduling | Host/session and source adapters | Shared across controls that inspect the same session. |
| Generic item presentation, selection, region selection, hit testing | Base control plus neutral provider/source contracts | Must not depend on `SampleAnnotation` or one product's domain classes. |
| Physical coordinates, calibration, units, machine/camera geometry, domain metadata | Host/source adapter | The control consumes neutral transforms and formatted metadata, not physical domain policy. |
| Rulers and measurement tools | Optional control-library add-on | A host adds them to one or more selected views. |
| Profile/plot/histogram surfaces | Optional add-on plus host data provider | The host supplies series or samples. The add-on owns presentation, not material acquisition. |
| Thresholds, palettes, window/level presets, display mapping UI | Optional add-on | Mapping is per viewport. Raw material payloads remain shared and unchanged. |
| Device-specific overlays and workflow panels | Host or optional add-on | No dependency from the base control to a specific workflow. |

Optional add-ons may ship in sibling assemblies or packages under the same library family, for example `InfiniteCanvas.Controls.Rulers` and `InfiniteCanvas.Controls.Profiles`. A consumer must not acquire those assemblies merely by referencing the base `InfiniteCanvas.Controls` package.

### 2.2 What belongs in the base control

The base control should own the mechanics needed by any material inspection task: a viewport camera, coordinate conversion, viewport sizing, navigation, generic item rendering/selection, region selection, frame acceptance, and extension lifecycle. It should not decide what a unit means, how a defect is classified, how a profile is calculated, or which colormap a plant uses.

Keep the public extension model small. The existing `BackgroundOverlay`, `ForegroundOverlay`, `FramePublished`, and `FrameLayersPublishing` hooks are a useful starting seam. They are not yet a complete add-on contract because they do not provide a shared coordinate context, explicit attach/detach lifecycle, typed region-change event, extension-owned revision, or transactional rules for host visual mutation.

Do not build a general plugin framework now. First build the shared frame/session contracts, then prove one real ruler or profile add-on through the same extension seam. Add a reusable `IViewportExtension`-style contract only when that vertical slice demonstrates what lifecycle and invalidation behavior it needs.

### 2.3 Display mapping needs a deliberate split

Keep a generic mapping hook in the rendering/composition path. Let an optional add-on supply the window/level, threshold, palette, gamma, or other mapping configuration and its UI. The host supplies calibration and units. Apply the mapping per viewport after reading shared raw payloads, or during that viewport's composition pass. Do not rewrite or duplicate the cached raw payload for every display preset.

This distinction matters for two views of the same material. An overview can show a broad dynamic range while a defect-detail view uses a narrow window or a different palette. Each view needs its own display revision and mapping snapshot while both refer to the same source and material revision.

## 3. Source-verified findings

| ID | Finding | Severity | Confidence | Disposition |
|---|---|---:|---:|---|
| V-01 | Shared session scheduling is not multi-viewport aware | P1 | 100% mechanism | Extend ICW-337/341 and the ICW-076 owner |
| V-02 | `CanvasFrame` is not the promised immutable frame context | P1 | 100% | Extend ICW-337/339/340 |
| V-03 | Region selection has no public change notification | P1 | 100% | Extend ICW-314/337 |
| V-04 | The canonical MVP contract still treats optional add-ons as required layers | P1 | 100% | Reconcile ICW-337 and the requirements registry |
| V-05 | The material payload contract is Gray8-specific | P1/P2 | 100% | Decide initial supported formats under ICW-343 |
| V-06 | External-host tests do not yet prove source-to-raster composition | P1 | 100% | Extend ICW-341/343 |
| V-07 | Existing extension hooks are not a complete add-on lifecycle | P2 | 100% | Prove one add-on before generalizing |
| V-08 | View area, fit state, and interaction configuration are incomplete | P2 | 94% | Extend ICW-337/313 |
| V-09 | Agentic test and architecture gates are too text- and timing-dependent | P1 | 100% examples | Add deterministic and compiled-boundary gates |
| V-10 | CI cannot currently reach its test and governance gates | P1 | 100% | Existing ICW-129 native dependency owner |

### V-01. Shared session scheduling is not multi-viewport aware

**Evidence.** `MainWindow` contains one `CanvasSurface`, one `_tileCoordinator`, and one `_backgroundTileMaterializer`. Its render path publishes one `ViewportInterestSet` at `MainWindow.xaml.cs` around line 664. `TileWorkCoordinator` stores a single `_interestSet` field and assigns it in `PublishInterestSet` around line 389. The coordinator uses that one set for queue prioritization and cancellation.

**Failure shape.** If two controls share this coordinator, the second control's `PublishInterestSet` replaces the first control's interest. A tile that remains visible in the first view can become non-interesting when the second view publishes. Queued work can then be canceled even though one view still needs it. Repeatedly giving each view its own coordinator avoids that cancellation collision but duplicates queue state and risks splitting cache admission, memory accounting, materialization ownership, and source identity.

**Required design.** Introduce a shared session or material service that owns source identity, scene state, the materializer, the cache budget, and coordinator lifecycle. Register one interest contribution per viewport. The scheduler aggregates the active contributions, preferably with key reference counts or a set union, and removes only the contribution belonging to a detached viewport. It must preserve the complete `(SourceId, TileId, ContentRevision, MipLevel)` cache key. Per-viewport mip requests may remain distinct cache variants.

Keep camera, selection, region, display mapping, and render sequence per control. Keep scene and layer revisions shared where the source data is shared. Give each view a stable viewport ID so logs and scheduling diagnostics can attribute interest, completion, cancellation, and rendering to the correct view.

**Acceptance test.** One shared fake inspection session feeds two controls. The controls use different cameras and different viewport sizes. Publish viewport A's interest, then B's. Assert that queued work required by A is not canceled when B publishes. Remove A and assert B's work remains. Repeat with overlapping and disjoint areas, different mip levels, source changes, and one control closing during active work.

### V-02. `CanvasFrame` is not the promised immutable frame context

**Evidence.** `CanvasFrame` carries a frozen `BitmapSource`, item list, `SpatialBounds Viewport`, counts, raster width/height, integer revision, `CanvasFrameIdentity`, and `CanvasLayerPlan`. It does not carry a reusable transform object, device scale, coordinate-system identifier, calibration mapping, unit metadata, or display-mapping configuration. The README tells add-on authors to repeat a projection formula based on `frame.Viewport`, `frame.Width`, and `frame.Height`. Annotation, region, and host overlay paths each contain their own projection calculations.

`CanvasFrameIdentity` already includes source session, scene, several layer revisions, display revision, selection revision, and render sequence. That is a strong freshness foundation, but a revision number does not provide the data or policy represented by that revision.

**Risk.** Every extension can independently implement world-to-screen conversion. One path can use device-independent units while another uses raster pixels. A ruler, selection handle, pixel readout, profile cursor, and annotation can then disagree at non-default DPI or after resize. The frame can also be internally consistent in revision numbers while its calibration or display mapping was obtained from a different host snapshot.

**Required design.** Add one immutable `FrameContext` or equivalent to the accepted frame. It should contain the captured world/material viewport, raster pixel size, viewport size in WPF device-independent units, device scale, stable source/scene/layer identity, and explicit coordinate conversion methods. It should define which coordinate spaces apply: material/world, raster pixel, viewport DIP, and screen/device pixel. Keep host calibration and physical units as optional host-provided transform/formatter data. Do not add machine-camera concepts to `InfiniteCanvas.Core`.

All frame-driven components must consume the same context or a stable projection subset. Do not recompute a second camera snapshot inside an add-on. Add inverse-transform and round-trip tests, including non-zero origins, anisotropic scales, fractional dimensions, high-DPI scale factors, and pixel-edge semantics.

### V-03. Region selection has no public change notification

**Evidence.** `CanvasControl.Region.cs` exposes `public SpatialBounds? SelectedRegion { get; private set; }`, but it has no `SelectedRegionChanged` event or bindable read-only dependency property. `CanvasControl` has a public `SelectionChanged` event for `SelectedItem`, so the two selection concepts have different observability.

**Impact.** The requested defect-detail viewport needs to know when the overview viewport's selected region changes. The host cannot subscribe to a typed event or bind to region state through the public API. Polling, reading private members, or coupling the detail view to the overview's implementation would defeat the reusable boundary.

**Required design.** Add a region-change notification with the new immutable region value, previous value if useful, and an explicit clear state. The region event must fire on create, resize, clear, frame/source replacement, and any host-driven region update. The host decides whether another viewport follows the selected region, fits it, or uses it as a query boundary. Keep independent `SelectedRegion` state per control; do not silently couple all controls to the same region.

**Acceptance test.** A consumer host subscribes to region changes, drags a region, edits a corner, clears it, and changes the source session. A second control follows the selected region by host policy while retaining its own camera and display mapping. Disposing or unloading the first view removes its event subscription.

### V-04. The canonical MVP contract still treats optional add-ons as required layers

**Evidence.** `docs/tasks/tickets/ICW-337-external-material-inspection-readiness.md` still lists rulers and at least one plot/profile surface in the minimum feature-layer matrix. `docs/requirements/functional-requirements-and-invariants.md` also describes display mapping, rulers, readout, and plot/profile as mandatory minimum layers. That conflicts with the user's later product decision that rulers and plots are optional add-ons.

The previous agent's claim that the core is simply '5 of 5' is not supported by the implementation. `CanvasLayerPlan` is an ordered list of eight descriptors. It does not implement eight generic layer renderers. The tile grid remains host-composed. Sparse imagery and source materialization remain in Rendering and host adapters. Pixel readout has a neutral source method, but the current value type is still sample-oriented Gray8 data.

**Required correction.** Update the target-consumer contract when the next product-planning batch touches ICW-337 and the requirements registry. Define mandatory base viewport capabilities separately from optional extension examples. The base MVP includes a raster surface, neutral item/annotation presentation, selection and region interaction, source/frame identity, coherent coordinate mapping, viewport sizing/navigation, and a safe optional-layer seam. Rulers, profiles, histograms, palettes, threshold presets, measurement tools, and domain workflow panels are not release blockers for the base control.

Keep readout semantics explicit: a minimal raw pixel probe can be part of the base control integration, but units, calibrated values, defect interpretation, and specialized measurements remain host or add-on capabilities.

Do not mark the MVP ready based on the presence of enum values or descriptors. Each claimed built-in capability needs a behavior test against a neutral consumer host.

### V-05. The material payload contract is Gray8-specific

**Evidence.** `BackgroundTilePayload` validates a one-byte-per-pixel array. Its documentation describes validated Gray8 pixels. `CanvasPixelSample` contains byte-valued background and defect samples. `BackgroundTileDescriptor` declares dimensions and tile priority, but not pixel format, channel count, row stride, color space, bit depth, or numeric range. By contrast, `CanvasFrame.Raster` accepts any frozen WPF `BitmapSource`.

**Decision required.** Confirm whether the first material-inspection consumer is strictly monochrome Gray8. If yes, call Gray8 the explicit v1 material contract and reject unsupported sources at the adapter boundary with an actionable error. Do not describe the current materializer as format-agnostic.

If the target includes RGB, multi-channel, 16-bit grayscale, or floating-point imagery, extend the neutral material descriptor and payload contract before building deeper domain adapters. Represent pixel format and row layout explicitly. Define whether the renderer converts to a display format or preserves source precision. Ensure the pixel probe reports the raw sample, display-mapped value, or both, with explicit semantics.

Do not store per-viewport display-mapped bytes as the shared raw cache payload. Different views must be able to apply different display mappings to the same raw tile without mutating source data or multiplying raw-cache residency.

### V-06. External-host tests do not yet prove source-to-raster composition

**Evidence.** `ExternalViewportHostTests.ExternalHost_MaterializesResidentPayloadAndPublishesNeutralFrame` requests a real `BackgroundTilePayload` from a neutral source and verifies resident lookup. It then publishes a separately created frozen `WriteableBitmap` as the frame raster. The fake source returns a constant byte value, and the test does not pass that payload through the production raster compositor.

**Gap.** The test proves materialization, identity, selection, and resident inspection as separate pieces. It does not prove that external payload pixels appear at the correct world position, mip, overlap order, or display mapping in the actual frame raster.

**Required test.** Use a small asymmetric pixel pattern with distinct corners and values. Resolve it through the external source and real materializer. Compose it through the production renderer. Verify selected output pixels at a non-zero tile offset. Add two overlapping sources with reversed input order, priority differences, and equal-priority tile-ID tie breaking. Then verify that the pixel readout reports the same contributing tile and sample that the compositor displayed.

Extend the same fixture to two viewports sharing one session. The overview and detail views must produce different raster windows from the same source payload without creating duplicate material caches or cross-canceling one another.

### V-07. Existing extension hooks are not a complete add-on lifecycle

**Evidence.** `CanvasControl` exposes `BackgroundOverlay` and `ForegroundOverlay` dependency properties. Each hosts one `UIElement`, so the README recommends composing multiple children in a `Grid`. `FrameLayersPublishing` and `FramePublished` provide frame callbacks. `CanvasLayerKind` is a closed enum of current built-in layer names.

**Limitation.** The current hooks do not standardize extension attach/detach, per-frame context delivery, extension revision, hit-test participation, coordinate space, layer ordering, or cleanup when a control unloads. A closed layer enum is also not a good place to add every future ruler, profile, histogram, measurement, or domain layer.

**Recommendation.** Keep the current overlay properties as the low-level escape hatch. Do not add optional feature types to the base enum. Once one ruler or profile extension is implemented, introduce the smallest common extension lifecycle it needs. Give extension layers stable IDs, order, visibility, revision, coordinate space, and explicit disposal. Keep extension assemblies dependent on Controls/Core, not the reverse. A host can attach different extensions to each view.

Add attach, frame-update, detach, failure, and repeated-attach tests. Verify an extension can be removed without leaving event handlers, WPF elements, timers, or references that keep a viewport alive.

### V-08. View area, fit state, and interaction configuration are incomplete

**Evidence.** `CanvasViewModel` has `SceneBounds`, `Viewport`, and a per-instance `Camera`. `ApplyZoomFloor` uses the full scene bounds. `CanvasControl.ViewportChanged` is an untyped event. The control input path fixes wheel zoom, left-drag pan, right-button anchor pan, Shift-wheel scrolling, Ctrl-drag region selection, and Up/Down selection cycling. The existing ICW-313 ticket is Proposed and user-deferred, with an August 22 note recommending a small immutable interaction-options model rather than a broad `IInputHandler` framework.

**Gap.** A full material viewport and a close-up defect viewport do not necessarily need the same fit policy or navigation extent. The current shared concepts do not distinguish the full material bounds, the navigable bounds, an optional focus/target region, and the current visible rectangle. A host also cannot configure the basic interaction modes without relying on the control's fixed key/button behavior.

**Recommendation.** Add a small per-instance viewport-area model. Keep the full material bounds distinct from the navigation bounds and an optional focus region. Add explicit `FitToBounds` or fit modes that accept the bounds to fit, rather than only fitting the whole scene. Emit a typed viewport-change notification with the accepted frame context and change reason, such as user pan, zoom, resize, fit, follow-live, or host synchronization.

Keep interaction configuration bounded and immutable. The host should be able to select approved wheel, modifier, pan, selection, and region behaviors for each control. Do not reintroduce the deferred general input-handler framework unless one concrete interaction strategy cannot be represented by those options.

### V-09. Agentic test and architecture gates are too text- and timing-dependent

**Evidence.** `CanvasBoundaryZeroReferenceTests` reads source files and searches for forbidden tokens or project-reference text. `FrameShellWiringTests` reads code-behind and counts occurrences of `FramePresenter.Child =`. These tests catch some accidental edits, but a matching string does not prove that the runtime contract works. A harmless rename can also fail a source-location assertion.

`TileWorkCoordinatorTests.cs` contains at least 21 fixed `Thread.Sleep` calls. Those tests wait for elapsed time rather than a specific state transition. They are slower than barrier-driven tests and can still pass or fail according to machine load.

`Directory.Build.props` enables analyzers and nullable warnings-as-errors, but it does not enable a repository-wide rule that all analyzer warnings fail the build. The CI workflow runs one Windows job serially. It does not collect or publish TRX/coverage results, run a formatting verification step, or run a separate documentation/architecture validation job.

**Required improvements.** Keep source-text tests only for narrowly defined source policy where the text itself is the contract. Replace behavior assertions with NUnit tests against public APIs and WPF STA consumer hosts. Replace sleep-based concurrency tests with `TaskCompletionSource`, explicit gates, and bounded waits for observable events. Add tests that prove the intended race interleavings, not merely that a worker usually finishes within 500 ms.

Add compiled-boundary checks. Build a minimal consumer project that references only `InfiniteCanvas.Controls` and its declared dependencies. Inspect the built project/assembly reference graph and public surface, rather than searching source strings. Fail if the base control references App, Rendering, or Spatial. Also compile at least one optional add-on against the public extension seam without adding that add-on as a dependency of the base control.

Extend task validation to parse all active ticket frontmatter and check: unique IDs, tracker-to-ticket parity, status consistency between ticket and trackers, valid dependency IDs, dependency cycles, repository-relative link targets, and acceptance criteria that name executable test or validation evidence. Keep historical archives exempt through an explicit manifest rather than filename heuristics.

### V-10. CI cannot currently reach its test and governance gates

**Evidence.** The latest workflow run for the fixed-point commit is [47030745889](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47030745889). Checkout and restore succeed. The Release solution build fails with MSB3030 because `inc/FastNoise2/bin/FastNoise.dll` is missing. Both Rendering target frameworks report the missing file. Core tests, Windows tests, benchmark build, task validation, and whitespace validation are all skipped.

**Recommendation.** Keep this under ICW-129. Add a reproducible, pinned native FastNoise2 build or verified native artifact provision step. Do not rely on an untracked local DLL. Add an early preflight that reports the exact missing dependency before MSBuild reaches a generic copy failure.

Reshape CI into parallel gates once the dependency can be provisioned: (G0) repository governance and task/documentation validation, (G1) portable Core/contract tests and compiled architecture checks, (G2) Windows build plus WPF STA and rendering tests, and (G3) benchmark compile/discovery smoke. Require the correctness gates for merges. Keep performance measurement as a scheduled or opt-in artifact rather than a noisy timing threshold on every pull request.

Add job timeouts, cancellation of superseded pull-request runs, `--logger trx` output, and upload of test results and coverage artifacts on both success and failure. Split the test project graph so a failure in a Windows/native renderer does not prevent truly portable Core contract tests from running. The current project named `InfiniteCanvas.Tests` references Rendering, and its project file also expects the native DLL, so it is not an independent portable gate today.

Pin the SDK policy explicitly with `global.json` or an equivalent documented selection. Keep the workflow's SDK and target framework aligned. Add `dotnet format --verify-no-changes` after establishing and fixing the baseline. Expand analyzer enforcement deliberately; do not switch every warning to errors before the existing warning baseline is understood.

## 4. Reassessed MVP scorecard

| Capability | Current evidence | Assessment |
|---|---|---|
| Independent control instance | Each `CanvasControl` constructs its own `CanvasViewModel` and camera | Implemented for one view |
| External scene/item boundary | `ICanvasSceneSource`, `ICanvasItem`, and provider contracts exist | Implemented at the basic item/frame boundary |
| Raster display and frame freshness | Frozen `BitmapSource`, frame identity, and stale-frame rejection exist | Implemented, but frame context is incomplete |
| Annotation visuals and item selection | Neutral item/provider path and `SelectionChanged` tests exist | Implemented for the current neutral item contract |
| Region selection | Draw/edit/clear implementation exists | Partial. No public change notification for host synchronization |
| Material acquisition and composition | Source-neutral materializer exists; external test does not compose its payload into the raster | Partial. End-to-end external rendering unproven |
| Shared session across multiple controls | One coordinator interest set and one sample host view are present | Not implemented or tested |
| Rulers and plot/profile | They exist in the target-consumer requirements but are not core implementations | Optional add-ons by product decision. Not base MVP blockers |
| Display mapping | Display revision exists, but no immutable per-viewport mapping snapshot is carried in `CanvasFrame` | Partial. Generic render hook and per-view test required |
| Material formats | Background payload and pixel sample are Gray8/byte based | Format support is limited or not yet documented |
| CI and agentic correctness gates | Agent skills, NUnit suites, benchmarks, and one CI workflow exist | Good foundation, currently blocked before tests |

The phrase 'core 5 of 5' should not be used as a readiness claim. It mixes control mechanics, host composition, renderer support, and metadata descriptors. Report capability by executable end-to-end evidence instead.

## 5. Agentic-development gate stack

The goal is to shorten feedback without making correctness dependent on a human remembering every cross-file invariant. Keep gates small, deterministic, and layered.

| Gate | Run | Fail fast on |
|---|---|---|
| G0 Governance | Ticket schema, tracker parity, links, dependencies, markdown checks, whitespace, formatting | Duplicate or drifting task identity, broken links, malformed documentation, formatting errors |
| G1 Contracts | Portable Core tests, frame-context tests, source identity tests, compiled dependency graph, minimal consumer build | Invalid transforms, stale identity acceptance, layer contract drift, forbidden assembly references |
| G2 WPF/Rendering | Windows solution build, STA control tests, raster exact-output tests, materializer/coordinator tests | UI lifecycle, pixel output, ownership, multi-viewport scheduling, stale publication |
| G3 Integration | Two-view shared-session host fixture, source reset/failure tests, live-ingest tests, add-on attach/detach tests | Cross-cancel, partial frame state, extension leaks, inconsistent readout/render result |
| G4 Performance evidence | Benchmark smoke on PR; full BenchmarkDotNet and runtime profile on schedule or demand | Missing benchmark coverage or material regression against a machine-specific baseline, not noisy single-run timing |

Recommended pull-request workflow:

1. Run G0 and G1 in parallel with restore/build dependency diagnostics.
2. Run G2 after native dependencies are provisioned. Keep Core tests independently runnable.
3. Run focused G3 tests for the changed subsystem. Run the full integration matrix for changes to frame identity, session scheduling, material payloads, or viewport lifecycle.
4. Upload test results and diagnostic artifacts even when a job fails.
5. Run benchmarks as non-blocking smoke on ordinary pull requests, and compare full baselines on scheduled or performance-focused runs.

### 5.1 Required architecture tests

- Build a minimal host that references the base Controls library without App, Rendering, or Spatial references.
- Assert the compiled project graph and public API, not source-text tokens.
- Build optional Ruler/Profile/DisplayMapping add-ons as independent projects. Verify that the base control does not reference them.
- Use two `CanvasControl` instances connected to one session. Assert independent cameras, regions, selections, viewport revisions, mapping settings, and extension lifetimes.
- Assert a viewport can close or unload while another viewport continues to materialize and render from the shared cache.

### 5.2 Required deterministic concurrency tests

- Use explicit gates to order `PublishInterestSet`, tile admission, cancellation, scene reset, and worker completion.
- Test cancellation while a second viewport still owns the same cache key.
- Test one viewport's interest being removed while another retains it.
- Test canceled worker completion after a replacement request and after a source-session reset.
- Test extension attach, frame update, exception, detach, and repeated detach.
- Test live ingestion with a failed second batch while the first batch is staged. Assert the chosen commit policy.

Do not use fixed sleeps as the main proof of synchronization. Use `TaskCompletionSource` with `RunContinuationsAsynchronously`, barrier-controlled delegates, and bounded timeout assertions. Timeouts detect a hang; they do not define the expected ordering.

### 5.3 Task and agent handoff integrity

Keep the existing repository agent instructions and skills. Add one reusable task-completion checklist that every implementation ticket follows:

- Name the source contract and the host-owned responsibility.
- Name the observable behavior and the test that proves it.
- Identify affected ADRs, requirements, and consumers before editing.
- Run the narrow test first, then the owning project, then the full relevant gate.
- Record exact command, result, and fixed-point commit in the task.
- Update one canonical ticket and synchronize both trackers in the same change.
- Do not mark work Done when a test is skipped or CI fails before its validation step.

Consider a lightweight `scripts/Validate-Repository.ps1` wrapper that runs task validation, link/dependency checks, project-boundary checks, formatting verification, and whitespace validation with deterministic exit codes. Keep each validator independently callable so agents can get a targeted failure message.

## 6. Existing task and document ownership

Do not create parallel tasks for the same work. Reconcile the following records when implementing this audit's recommendations:

| Existing owner | Current recorded state | Reconciliation needed |
|---|---|---|
| ICW-337 External material inspection readiness | Proposed Epic | Rewrite its target-consumer matrix so rulers, plots, profiles, and mapping presets are optional add-ons. Keep shared frame context, multi-viewport session, area model, and core interaction requirements. |
| ICW-338 Immutable frame and payload ownership | In Progress | Include the immutable `FrameContext` and any stable per-view mapping snapshot without weakening item/payload ownership rules. |
| ICW-339 Semantic viewport identity | In Progress | Distinguish shared session/scene revisions from per-viewport render/display/selection revisions. |
| ICW-340 Atomic layer publication | In Progress | Define generic extension-layer ordering and failure/cleanup behavior. Do not add a central enum member for each domain add-on. |
| ICW-341 External host parity and runtime stress | In Progress | Add two viewports sharing one session and a real external-payload-to-raster composition test. |
| ICW-343 External material and annotation adapters | Proposed | Decide Gray8-only v1 or general pixel formats. Keep domain and calibration details in host adapters. |
| ICW-349 Demo canvas host extraction | In Progress | Extract a host-owned session/service that can attach to multiple `CanvasControl` instances. |
| ICW-313 Interaction handler abstraction | Proposed, user-deferred | Keep deferred. Replace broad `IInputHandler` work with bounded per-view interaction options only when the host matrix requires it. |
| ICW-005 DPI-aware resize and surface policy | To Do | Tie device scale and viewport DIP/pixel behavior to the frame-context contract. |
| ICW-129 FastNoise2 noise/native runtime | In Progress | Provision the native DLL deterministically so CI can reach tests. |
| ICW-335 CI submodule checkout | Done | Keep the managed submodule fix. It does not provision the native DLL. |

The functional requirements registry and ICW-337 currently conflict with the user's optional-add-on decision. Update those canonical records together with the next architecture decision. The README already describes host overlays and manual projection; replace the repeated formula with the shared frame-context API when that API lands.

## 7. Recommended implementation order

1. **Restore CI.** Provision the pinned native FastNoise2 DLL under ICW-129 and run the full existing workflow. Do not expand test gates on top of a build that cannot complete.
2. **Reconcile the MVP spec.** Update ICW-337 and the functional requirements registry to distinguish required base control behavior from optional add-ons. Record the ownership split in ADR-0007/0008 or a focused new ADR.
3. **Define immutable `FrameContext`.** Add coordinate spaces, conversion functions, raster size, viewport DIP size, device scale, source/scene/layer revisions, and host-supplied calibration/units metadata.
4. **Close the viewport interaction contract.** Add region change notification, explicit area/focus/fit semantics, typed viewport change reasons, and bounded per-instance interaction options.
5. **Extract shared `InspectionSession`.** Move scene/materializer/coordinator/cache ownership out of `MainWindow`. Register per-viewport interest and aggregate it without cross-cancellation.
6. **Prove real external rendering.** Adapt a neutral source payload through the production compositor. Decide supported pixel formats and add exact-output mapping tests.
7. **Prove optional extensions.** Implement one ruler or profile extension in a separate assembly. Attach it to only one of two views. Validate lifecycle and per-viewport mapping.
8. **Install the agentic gate stack.** Replace timing/source-text tests in the high-risk paths, add compiled architecture checks, and parallelize CI gates with artifacts.

Do not start by extracting every input handler or building a generic plugin framework. The frame, session, and lifecycle contracts are prerequisites. A first ruler/profile vertical slice should shape the smallest extension API.

## 8. Assumptions and open decisions

- The user decision in the supplied conversation is authoritative: rulers, plots, profiles, and display-mapping UI are optional add-ons, not base control requirements.
- The first external material consumer's pixel formats are not specified. This audit does not assume all materials can be represented as Gray8.
- Host calibration can be represented as neutral conversion data or a provider. Core must not own machine-specific units, camera geometry, or inspection-domain semantics.
- The relationship between overview selection and detail viewport navigation is host policy. The base control must publish region changes and accept host-driven focus/fit commands.
- The audit did not run a local .NET build, Windows WPF test suite, runtime stress test, or benchmark. The cited CI run is the observed build evidence.
- This report does not modify task statuses, requirements, ADRs, or source code. It records the reconciliation required before implementation changes.

## 9. Source ledger

All source links below are pinned to the audited fixed point.

- [Latest CI run, fixed-point HEAD](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47030745889)
- [CI workflow](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/.github/workflows/ci.yml)
- [MainWindow render orchestration](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.App/MainWindow.xaml.cs#L607-L680)
- [CanvasControl frame and event contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L218-L280)
- [CanvasControl region state](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L1-L90)
- [CanvasFrame](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Controls/CanvasFrame.cs)
- [Frame identity and built-in layer plan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs)
- [Neutral scene source](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Core/ICanvasSceneSource.cs)
- [Tile contracts and single viewport interest set](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs)
- [Tile coordinator interest publication](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L389-L455)
- [Gray8 pixel sample](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/src/InfiniteCanvas.Core/CanvasPixelSample.cs)
- [External viewport host test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs)
- [Consumer host tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs)
- [Source-text boundary tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/tests/InfiniteCanvas.Tests/CanvasBoundaryZeroReferenceTests.cs)
- [Frame shell source-text tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/tests/InfiniteCanvas.Tests/FrameShellWiringTests.cs)
- [Coordinator tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs)
- [Agent instructions](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/.github/agents/infinitecanvas.agent.md)
- [Codebase audit skill](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/.github/skills/codebase-audit/SKILL.md)
- [Task validation script](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/scripts/Validate-TaskTracker.ps1)
- [ICW-337](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-337-external-material-inspection-readiness.md)
- [ICW-338](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-338-immutable-frame-and-payload-ownership.md)
- [ICW-339](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-339-semantic-material-viewport-identity.md)
- [ICW-340](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-340-atomic-material-layer-plan-publication.md)
- [ICW-341](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-343](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-343-external-material-and-annotation-adapters.md)
- [ICW-349](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-349-demo-canvas-host-surface-extraction.md)
- [ICW-313](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/tasks/tickets/ICW-313-input-handler-abstraction.md)
- [Functional requirements registry](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/requirements/functional-requirements-and-invariants.md)
- [ADR-0007](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/ADR/0007-canvas-reusable-component-boundary.md)
- [ADR-0008](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/9737722772af04f98a03ddc7107b68e6f81e9f95/docs/ADR/0008-external-material-and-annotation-adapters.md)
- [Previous deep-dive peer audit](infinitecanvaswpf-deep-dive-peer-audit-26-12-02-21-47-07.md)

---

**Conclusion:** The base control is a credible single-viewport foundation. The next MVP increment is a shared frame context, region/area observability, and one shared session with per-viewport interest. Optional rulers, profiles, and display-mapping tools belong in independent add-ons. Build and test gates must become deterministic before parallel agent implementation can safely accelerate.
