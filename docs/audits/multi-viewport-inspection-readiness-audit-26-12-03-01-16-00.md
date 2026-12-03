# Multi-Viewport Inspection Readiness Audit

**Report ID (SHA-256 scope identity):** `5946592dc70182e6964d41e87345cf017c362d74e3086b684a542b9db1badc1f`  
**Repository:** [TheMasonX/InfiniteCanvasWPF](https://github.com/TheMasonX/InfiniteCanvasWPF)  
**Branch:** `main`  
**Fixed point:** `6f2fd3fa6616ab0eb9f34c1f94274b8285d470e4`  
**Audit time:** 2026-12-03 01:16 America/Chicago  
**Review type:** Delta source audit, multi-viewport product-contract review, performance/reliability review, and agentic-engineering review

## 1. Executive summary

The latest implementation is materially closer to a usable external viewport than the previous fixed point. It now has an encoded TIFF/PNG tile adapter, a source-to-materializer-to-compositor test, world/raster projection helpers, named-source stale-frame rejection, and a successful CI run at the current `main` head.

That progress does **not** establish a multi-viewport inspection system.

The present application still creates one `CanvasControl`, one camera/render loop, one `TileWorkCoordinator`, one `BackgroundTileMaterializer`, one pinned-key set, and one viewport-interest set. More importantly, both the coordinator and materializer currently store a single replaceable viewport-interest/pinning snapshot. Two controls can have separate local camera state, but sharing the current scheduling/cache services would cause one view to overwrite the other's interests. Giving each view a separate coordinator/materializer would avoid that overwrite while duplicating queues, reservations, caches, and memory budgets.

The next architectural step should therefore be a deliberate **shared inspection session with independently configured viewport instances**:

- The session owns source identity, acquisition adapters, immutable scene/data revisions, shared raw material payloads, global cache/memory budgets, bounded work scheduling, and diagnostics.
- Each viewport owns its own camera, viewport dimensions, frame context, selection/focus state, layer visibility and display mapping, render sequence, and frame-surface lifetime.
- A host composes any number of viewport instances into its own layout. For example, two overview panes can inspect the top and bottom material surfaces while one or more detail panes show selected defects at higher magnification.
- Host policy links panes where appropriate. Selecting a region in an overview can direct a detail pane to fit that region, without sharing or coupling the two cameras.
- Layers and data sources are extensible through neutral contracts. Domain-specific rulers, profiles, defect workflows, physical calibration, and display presets remain optional host/add-on capabilities rather than mandatory base-control features.

**Readiness verdict:** the repository has a credible single-viewport control and an improving external Gray8 material path. It is not yet ready to claim safe, performant multi-viewport operation over one shared live inspection session. Confidence: **98%**.

This audit is based on current repository source, requirements, tickets, previous audits, and the latest GitHub Actions result. It does not claim a fresh local build, a real customer/provider integration, or measured multi-viewport runtime performance.

## 2. Baseline and changes since the prior audits

### Fixed point and verification

The prior viewport-MVP audit was fixed at `9737722772af04f98a03ddc7107b68e6f81e9f95`. The current `main` head is `6f2fd3fa6616ab0eb9f34c1f94274b8285d470e4`; the repository comparison reports five commits ahead and no commits behind that prior fixed point.

The current head's [GitHub Actions run 47056256812](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47056256812) completed successfully. Both `quality-gates` and `build-and-test` jobs succeeded. CI now provisions the pinned FastNoise native library, runs task/whitespace checks separately from the build job, applies job timeouts, and uses test-host hang timeouts. This resolves the previous audit's immediate clean-checkout/native-DLL and serial-quality-gate concerns at this fixed point. A passing CI run is not evidence that multi-viewport behavior exists.

### Material progress

Commit `c4cd7ab447f0261eeee01ecdea93850ea9a331c2` adds:

- `EncodedImageTileSource`, which decodes a TIFF/PNG stream for a requested tile, applies configured quarter-turn orientation, and produces the requested canonical mip.
- `RenderMaterialSnapshot`, which composes descriptors and resident payloads into a frozen WPF bitmap.
- A Windows integration test that uses a generated lossless TIFF fixture, passes its Gray8 payload through the materializer and production compositor, and checks all 64 BGRA output pixels.
- Frame-level `WorldToRaster` and `RasterToWorld` helpers and tests for a non-zero origin and unequal scale axes.
- Named-source replacement behavior that clears the displayed state and rejects late frames from the replaced source.
- A mip-selection overload that uses projected pixel pitch per native source pixel.

These are useful single-view/source-neutral seams. The TIFF test is a deterministic synthetic fixture, not a real acquisition provider or an external application's end-to-end integration. The active application path still uses sample-owned tile and annotation objects and its one-window render orchestration. The payload contract is still Gray8.

### Status of earlier findings

| Previous concern | Current disposition |
|---|---|
| Clean-checkout CI native dependency and slow quality feedback | **Resolved at this fixed point:** latest remote quality and build/test jobs passed. |
| No materializer-to-raster proof | **Improved / narrow proof added:** encoded TIFF fixture reaches the compositor and exact pixels are checked. Still not a real-provider/host-parity proof. |
| No world/raster inverse projection on the accepted frame | **Partially resolved:** frame helpers now exist. They are not a complete shared world/raster/DIP/device/calibration context. |
| Dataset switch and late-frame protection | **Improved:** named source identity is cleared and checked by the control. Multi-view/session concurrency is not tested. |
| Single viewport scheduler/pinned set | **Still open and now the primary blocker:** one mutable interest snapshot and one mutable pinned-key set. |
| Region selection observability and detail-view linking | **Still open:** `SelectedRegion` is privately set, with no public changed notification or external fit-to-region contract. This has become a direct requirement in the requested multi-pane workflow. |
| General layer/add-on lifecycle | **Still open:** fixed layer kinds and two single-element WPF overlay slots are not a general independently managed layer collection. |
| Source and annotation adapter isolation | **Still open:** ICW-343 and ICW-349 remain In Progress; sample-specific orchestration remains in `MainWindow`. |
| Frame context, physical calibration/units, and per-view display mapping | **Still open:** revisions exist, but their associated immutable values and transforms are not part of a shared accepted context. |
| Frame-surface handoff and cost | **Still needs a decision/evidence:** ICW-375 records that the active host publishes a frozen bitmap copy and that the historical composition-fenced pool is not the active path. |

## 3. Product model: session, viewports, and host layout

Do not turn the base control into a layout manager or hardcode top/bottom/defect concepts into it. Those are host composition roles. The reusable library should make any viewport instance independently usable and safely connectable to shared session services.

### 3.1 Recommended ownership

| Concern | Owner | Required behavior |
|---|---|---|
| Material/acquisition session | Host-supplied session adapter and shared session services | Own source sessions, source health, acquisition/revision identity, raw material access, and shutdown. |
| Shared materialization and cache | Session | One bounded cache budget and one bounded scheduling/concurrency policy across all attached views. Coalesce identical source/tile/revision/mip work. |
| Spatial and annotation data | Host-supplied providers/adapters | Query items/features by world bounds and stable identity. Avoid concrete sample or customer domain types in Core/Controls. |
| Viewport camera and size | Individual `CanvasControl` instance | Independent camera, viewport size, zoom limits, navigation, and resize behavior. |
| Frame context and surface | Individual viewport frame | Immutable snapshot of the exact source/data revisions, transform, dimensions, display state, and render sequence used to compose that view. |
| Selection and focus | Viewport-local state plus optional host coordination | A view can select independently. The host may publish a selected ROI/defect to another view through a typed contract. |
| Layer configuration | Per-view configuration over shared layer/data providers | Independent visibility, order, opacity, display mapping, hit-test policy, and invalidation. |
| Pane layout | Host application | Splitters, tabs, docking, pane sizing, pane count, and role assignment. The base viewport only reacts to its allocated size. |
| Diagnostics | Session and viewport | Session-wide resource totals plus per-viewport attribution for scheduling, rendering, cache demand, frame latency, cancellation, and errors. |

Separate immutable **session data identity** from **view-frame identity**. Source/session revisions are shared; camera, view size, display mapping, per-view layer configuration, selected region, and render sequence are view-specific. Do not duplicate raw payloads just because two views render them differently.

### 3.2 Representative consumer scenario

The first multi-viewport proof should exercise a layout equivalent to:

1. **Top-material overview:** a large, wide viewport showing the top surface, with its own camera and overview layers.
2. **Bottom-material overview:** a second large viewport showing the bottom surface. It may use a distinct source ID or source coordinate frame and its own calibration adapter.
3. **Defect detail viewport(s):** one or more smaller panes showing a selected defect or region at high magnification. These need independent zoom, pixel density, image resolution/mip choice, labels, pixel inspection, and optional overlays.

The host may arrange those panes side by side, vertically, in tabs, or in a dock layout. The control must tolerate materially different widths, heights, aspect ratios, DPI values, and visibility states. It must not assume every viewport has the same render target or camera.

A typical interaction is: the operator draws a region in the top overview; the host receives a typed region-change event; the host selects a defect or region and directs a detail pane to fit that target; the detail pane uses its own camera and higher-resolution requests. The overview camera stays unchanged. A second detail pane may remain locked to another defect. Whether camera navigation is linked between overviews is an explicit host policy, not an implicit shared-camera side effect.

A source/coordinate-frame identity is important here: top and bottom surfaces may share a material/session lifecycle but have different physical origins, orientation, dimensions, or calibration. A detail pane must not accidentally interpret coordinates from the wrong surface or source.

## 4. Source-verified findings

### MV-01 — Shared tile interest and cache pinning are single-viewport state

**Severity:** P1 — blocks the shared-session multi-viewport MVP  
**Confidence:** 100% on the current mechanism

**Evidence**

- [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs): `_interestSet` is a single field; `PublishInterestSet` assigns the incoming set to it and cancels queued work not contained in that set.
- [BackgroundTileMaterializer.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs): `SetPinnedKeys` clears `_pinnedKeys` and replaces it with the supplied keys.
- [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs): one `_tileCoordinator`, one `_backgroundTileMaterializer`, one `CanvasSurface`, one `_camera`, and one render path publish one viewport's interest.

**Failure shape**

If viewport A publishes interest and viewport B then publishes its interest to the same coordinator, B replaces A's interest. Queued tile work still needed by A can be canceled. B can also replace the materializer's pinned set, allowing eviction of tiles still required by A. A single combined set is necessary for cancellation safety, but the current `ViewportInterestSet` also carries one camera center, selected mip, and one distance-scoring function; a naive union loses the distinct priority context of each view.

Creating a separate coordinator and materializer per pane is not an acceptable workaround: it fragments cache residency and byte budgets, duplicates source decoding/materialization, multiplies worker concurrency, and makes memory consumption depend on the number of controls.

**Required direction**

Introduce a session-owned viewport-interest registry. Each viewport registers with a stable `ViewportId`, publishes a replaceable immutable interest snapshot, and unregisters/disposes its registration on detach. The session derives:

- A union/reference-counted set of all keys needed by any active viewport. Work is canceled only when no viewport/claimant needs it.
- Shared pinning for every key required by at least one active view.
- Per-key priority contributions from all requesting views, preserving visibility vs prefetch, view focus/urgency, distance, and target mip context. Do not compress several views into one center-distance function.
- Per-view diagnostics and deterministic tie-breaking so a close-up pane is not starved by a large overview.
- Explicit behavior for hidden/collapsed panes, source replacement, and viewport disposal.

Deduplicate the same complete key `(SourceId, TileId, ContentRevision, MipLevel)` across views. Different mip levels remain distinct payload keys where both are required.

**Acceptance tests**

- Two controls share one session, coordinator, materializer, and cache budget.
- A requests key K; B publishes a disjoint interest set; K remains admitted and is not canceled/evicted while A still needs it.
- A and B request the same key: one materialization runs and both consumers can use the resident result.
- A and B request different mip keys for the same source tile: both are tracked and charged to the same budget.
- Unregistering A removes only A's interest; B's queued/running work and pins remain.
- Rapid view changes, hide/show, source revision changes, and close during generation cannot leak claimants, reservations, or pinned keys.
- Queue ordering remains deterministic while balancing overview and active detail demand.

### MV-02 — The accepted frame still lacks one shared immutable viewport context

**Severity:** P1  
**Confidence:** 99%

**Evidence**

[CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs) now provides `WorldToRaster` and `RasterToWorld`, using `Viewport`, `Width`, and `Height`. It carries the frozen raster, visible items, world viewport bounds, dimensions, identity, and layer plan.

It does not carry the captured camera transform, viewport dimensions in WPF device-independent units, device scale/DPI, coordinate-frame identity, or calibration/unit mapping. Region projection in [CanvasControl.Region.cs](../../src/InfiniteCanvas.Controls/CanvasControl.Region.cs) uses its own viewport/actual-layer-size math. Selection/hit testing in [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs) captures the camera separately. Host overlays consume the frame through the event hooks and can still implement projection independently.

**Risk**

With unequal pane sizes, anisotropic scaling, non-zero physical origins, rotation, or per-camera calibration, independently implemented transforms can disagree. Raster pixels, WPF DIPs, physical/material coordinates, pointer coordinates, annotations, region handles, pixel probes, and future measurement/profile tools must use exactly the same accepted snapshot. A transform recomputed after resize or camera movement must not be mixed with an older frame.

**Required direction**

Introduce a small immutable `ViewportFrameContext` (or equivalent) created once for each accepted view frame. It should identify the source/coordinate frame and contain the captured camera/projection, frame world bounds, raster pixel dimensions, viewport DIP dimensions, DPI/device scale, and view/frame revisions. Expose well-defined conversions among material/world, raster pixel, viewport DIP, and device/screen spaces, including inverse mapping and documented pixel-edge/center conventions.

Calibration and physical units should be supplied through a typed host adapter or optional transform/metadata object. Do not put camera hardware models or product-specific unit policies in Core. The same context must be passed to raster composition, overlays, hit testing, selection, pixel readout, and optional extensions. Keep session identity distinct from view identity.

**Acceptance tests**

Round-trip and pixel-anchor tests cover non-zero origins, anisotropic source pitch, high DPI, unequal pane dimensions, rotation/orientation, resize during pending render, extreme but valid coordinates, and source/coordinate-frame replacement. Assert that hit testing, selection outlines, ROI boundaries, readout, and an overlay all map the same known world points to the same pixels.

### MV-03 — Cross-view region/focus workflow has no public contract

**Severity:** P1 for the requested overview/detail workflow  
**Confidence:** 100%

**Evidence**

[CanvasControl.Region.cs](../../src/InfiniteCanvas.Controls/CanvasControl.Region.cs) declares `SelectedRegion { get; private set; }` and updates it internally on drag completion. There is no public region-changed event or bindable read-only notification. The public event surface in [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs) includes `ViewportChanged` and `SelectionChanged`, but no region notification. Fit-to-width/height behavior remains in the sample host rather than being a reusable target/focus-area contract.

The earlier council review reasonably deferred adding a region event without a consumer. The requested overview-to-detail interaction is now an explicit consumer scenario, so that deferral no longer applies.

**Required direction**

Expose a typed, immutable region-change notification (or equivalent bindable state) with create/update/clear semantics. Add a minimal public way to set/fit a target/focus area in a viewport, including fit-to-width, fit-to-height, and fit-with-padding behavior. Keep the distinction clear between:

- the region selected by the user in a particular view;
- the target/focus area a host asks another view to display;
- the current navigable and visible bounds.

The host coordinates views. Do not make one CanvasControl directly own or mutate another CanvasControl's camera. Define whether user interaction in a detail pane breaks a host's follow-selection behavior and how follow can be resumed.

**Acceptance tests**

A consumer host selects, edits, and clears a region in overview A. It receives exactly one correctly ordered notification per committed change. It directs detail B to fit the target while A's camera remains unchanged. Detail C may remain focused on another item. Unloading a source view detaches the event/registration without retaining the control.

### MV-04 — Layer composition is not yet a general extensible layer contract

**Severity:** P1/P2 — P1 for extension-heavy consumer readiness  
**Confidence:** 99%

**Evidence**

[CanvasFrameIdentity.cs](../../src/InfiniteCanvas.Core/CanvasFrameIdentity.cs) defines a fixed `CanvasLayerKind` enum and an ordered `CanvasLayerPlan` of descriptors containing kind, visibility, and revision. This is useful built-in metadata, but it is not a generic independently supplied layer source/renderer contract.

[CanvasControl.Overlays.cs](../../src/InfiniteCanvas.Controls/CanvasControl.Overlays.cs) exposes one `BackgroundOverlay` UIElement and one `ForegroundOverlay` UIElement. The sample host groups web-edge, tile-grid, and slit visuals into one WPF Grid in the background slot. That demonstrates composability by the host, but does not provide per-layer identity, lifecycle, invalidation, interaction, coordinate-space, or independent visibility contracts.

**Risk**

Every new domain overlay can add more host-side composition code and hidden coupling. A layer can use a different transform, survive after its source is replaced, update out of order, or continue expensive work while hidden. Adding every new concept to `CanvasLayerKind` makes the neutral core depend on a growing list of domain concepts.

A single WPF `UIElement` cannot be parented into multiple visual trees simultaneously. Shared data/provider state can be reused, but each viewport needs its own visual/layer instance or renderer state.

**Required direction**

Keep the base layer contract small and neutral. Represent each layer with stable identity, source/revision, z-order, visibility, coordinate space, clipping, opacity, invalidation, and an explicit hit-test/input policy. Publish immutable per-frame layer snapshots against the same frame context. Let a source/provider supply data and let a layer renderer present it; do not make the base canvas know what a defect, ruler, web edge, profile, or camera region means.

Use typed layer/provider contracts and a collection/registration lifecycle rather than adding an enum member for every feature. Define attach, detach, replacement, cancellation, and ownership rules. Keep WPF visual creation and mutation on the owning dispatcher. Do not build a broad plugin framework before proving a vertical slice: first integrate one custom guide/measurement layer and one detail-image/annotation layer through the proposed contract.

### MV-05 — Material and scene data are only partially source-neutral; Gray8 is the actual payload contract

**Severity:** P1  
**Confidence:** 100%

**Evidence**

- [BackgroundTileContracts.cs](../../src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs) describes and validates a one-byte-per-pixel Gray8 `BackgroundTilePayload`. A descriptor carries source/tile/revision, bounds, native pixel dimensions, placeholder, and priority, but no pixel format, channel count, row stride, bit depth, color space, or numeric range.
- [CanvasPixelSample.cs](../../src/InfiniteCanvas.Core/CanvasPixelSample.cs) exposes byte-valued background, defect, and display samples.
- [EncodedImageTileSource.Windows.cs](../../src/InfiniteCanvas.Rendering/EncodedImageTileSource.Windows.cs) can decode TIFF/PNG, rotate, and create mips, but converts non-Gray8 inputs to Gray8 before constructing the payload.
- [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs) still owns `SampleImageTileSource`, `SampleImageTile`, `SampleAnnotation`, sample tile geometry, and a sample-specific scene/render orchestration path. ICW-343 and ICW-349 remain In Progress.

**Risk**

The new encoded adapter proves the adapter seam for a known monochrome fixture; it does not make the material contract format-agnostic. Converting a higher-bit-depth source to Gray8 at ingestion discards source precision. A top/bottom overview and a defect detail pane may require different display mappings or resolution, but those choices must not mutate or duplicate the shared raw payload.

**Required direction**

Before expanding adapters, approve a v1 capability matrix with the first consumer. Make the format boundary explicit. If v1 is Gray8-only, reject unsupported input with a clear adapter error and document that as a product limit. If the consumer needs Gray16, RGB/BGRA, multi-channel, or floating-point imagery, represent format, channels, stride, orientation, and value range explicitly and preserve source precision through the shared material cache.

Separate raw material data from per-view display mapping. The overview and defect detail may use different window/level, threshold, palette, gamma, or channel selections over the same source payload. Display configuration and its revision belong to each view frame; the raw cache key must remain source/tile/content-revision/mip based. Define pixel-probe semantics explicitly: raw source value, displayed value, or both.

Keep scene/annotation providers independent from material acquisition where their lifetimes and update rates differ. The host may expose multiple named sources in one session; do not assume one source ID or one coordinate frame represents every physical surface.

### MV-06 — The sample host and current tests still exercise one viewport at a time

**Severity:** P1  
**Confidence:** 100%

**Evidence**

- [MainWindow.xaml](../../src/InfiniteCanvas.App/MainWindow.xaml) declares one `CanvasSurface`.
- [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs) binds one `_camera` to `CanvasSurface.ViewModel.Camera`, creates one coordinator/materializer, and renders from `CanvasSurface.GetViewportSize()`.
- [ExternalViewportHostTests.cs](../../tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs) now proves a TIFF-fixture materialization/compositor path, source-key separation using separate hosts, and named-source switching on one control. It does not prove two controls sharing one coordinator/materializer/cache/session.
- The consumer-host tests prove control reuse by a second host, but a second host is not a multi-pane shared-session test.

**Required direction**

Build a small Windows reference host/harness with at least two overview controls and one detail control. Use a WPF Grid/Splitter or equivalent host layout to give each control a different real viewport size. Share one session and all session-level resource services. Keep every camera, frame, layer configuration, display mapping, and selection view-local. Add a second detail pane in a stress variant.

This harness should be a real consumer-style integration fixture, not another synthetic-only demo feature. It should let an implementer compare the overview/detail result from the same data, resize panes, switch sources, hide/show views, and close a view during active work.

### MV-07 — Multi-view performance needs one global resource policy and per-view attribution

**Severity:** P1/P2  
**Confidence:** 97%

**Evidence**

The materializer has one byte budget and one pinned-key set; the coordinator has one concurrency limit and one current interest context. These are sensible session-level concepts, but the interest and pinning APIs are currently single-view replacement operations. The application uses one scratch compositor and one output viewport. No current benchmark measures multiple view compositions and image-source requests competing within one shared budget.

ICW-347 remains In Progress. Its aggregate annotation benchmark results (4.678 ms for 100,000 boxes and 44.535 ms for 1,000,000 boxes) are not a complete WPF frame/presentation measurement; the ticket still requires matched Release runtime evidence. ICW-375 also records an unresolved active frame-surface handoff/copy-cost decision.

**Required direction**

Adopt one session-wide bounded policy, with per-view reporting:

- Shared raw tile cache, byte accounting, admission, eviction, and source decode coalescing.
- A global cap on active source/materialization work; do not multiply the coordinator's worker count by viewport count.
- Per-view interest, priority, cancellation, and frame coalescing.
- Per-view raster/frame surfaces with strict ownership; one pane's next frame or disposal must not mutate a bitmap still displayed by another pane.
- A total budget for cached raw payloads, in-flight payloads/reservations, composed BGRA surfaces, overlay caches, and WPF-retained visuals.
- Hidden/collapsed panes release or downgrade interest and stop unnecessary composition while preserving the host's desired camera state.
- Bounded annotation/label work and spatially culled overlay queries for each view.

Measure the total session, not only one pane: p50/p95/p99 input-to-present latency, frame duration per view, dropped/coalesced frames, tile/provider latency, queue age, cache hits/misses, decode/materialization throughput, bytes reserved/resident/pinned, composed surface bytes, allocations, process working set, and UI-thread stalls. Report behavior with one, two, and several active panes, including a heavily magnified defect pane competing with a large overview.

A 60 FPS target implies a 16.67 ms frame budget, but the acceptance condition must say whether that applies to each active viewport, to the session as a whole, and under what update/annotation/provider workload. Do not assume the single-view aggregate box benchmark proves this.

### MV-08 — Current layer/data lifecycle needs explicit per-view attach/detach and invalidation rules

**Severity:** P2  
**Confidence:** 96%

A viewport can be unloaded, hidden, resized, rebound to a source, or removed while shared acquisition continues. The existing control has Loaded/Unloaded hooks for its live source subscription, but there is no unified registration that covers interest, layer providers, pointer/selection subscriptions, render requests, and diagnostics as one viewport lifetime.

Define an idempotent viewport/session registration object. Disposal must detach every event and layer subscription, withdraw interest and pinned keys, cancel only that view's pending work, release its frame/overlay resources after WPF no longer references them, and leave shared session resources alive while other views remain attached. Session shutdown should close new admission before disposing shared cancellation and native resources.

This is also the point to resolve ICW-369 through ICW-376 with deterministic reproductions. The 2026-12-03 council explicitly deferred implementation of those coordinator findings until each is reproduced by a deterministic test; do not treat the audit descriptions alone as proof of every race.

### MV-09 — Agentic development has a working CI foundation but lacks the multi-view behavioral gates

**Severity:** P1/P2  
**Confidence:** 97%

**What is working**

- Repository-specific agent instructions and audit/profiling skills.
- Requirements registry, ADRs, task schema/validator, and active-task tracking.
- Core logic tests and WPF STA integration tests.
- BenchmarkDotNet projects.
- Latest CI quality and build/test jobs both pass. Quality checks no longer wait behind a failed build, and hung test hosts are bounded.

**Remaining weaknesses**

- Existing test coverage does not exercise multiple controls sharing one session, cache, coordinator, or source provider.
- Some architecture/wiring tests, including `FrameShellWiringTests`, read source files and assert on text. These can pass despite behavior being broken and can fail on harmless refactors. Keep such checks only for deliberate structural policies; prefer behavioral tests for runtime guarantees and compiled assembly-reference tests for dependency boundaries.
- Coordinator race findings are not yet pinned by deterministic interleaving tests. Use injected schedulers/barriers and controllable provider completions rather than fixed sleeps or timing assumptions.
- CI builds the benchmark project but does not establish a repeatable multi-view performance regression gate.
- Task validation catches schema errors but does not by itself prove that a `Done` task's evidence is current, its acceptance criteria are met, or cross-document ownership/status links are consistent.

**Recommended agentic gates**

1. A fast platform-independent job for Core tests, task validation, whitespace, and compiled project-boundary checks where feasible.
2. Windows STA behavior tests for frame publication, dispatcher affinity, pane resize/unload, overlay lifecycle, and shared-session teardown.
3. Deterministic concurrency tests for interest registration/update/removal, shared-key coalescing, reset/re-request, cancellation, reservation release, and disposal.
4. A semantic task validator: unique IDs, valid related/dependency links, no Done row with failing test evidence, explicit supersession, and no unresolved "next step" on a Done task.
5. A small repeatable benchmark suite for one/two/several panes, with fixture/workload metadata and allocation/memory guardrails. Keep wall-clock frame-rate thresholds in a controlled Windows environment; use stable byte/count invariants on noisy shared runners.
6. Every agent handoff must name the fixed commit, invariant, exact source/test surfaces, focused test command, broader validation command, known unresolved risks, and proof expected before closure.

Keep the CI surface fast and failure-oriented. Do not add broad analyzers, packages, coverage infrastructure, or generic plugin frameworks without a demonstrated benefit; first add tests that prevent multi-view regressions.

## 5. Base viewport MVP versus optional extensions

The current requirements registry and ICW-337 still list rulers, plots/profiles, and display mapping/threshold as minimum feature layers. That conflicts with the user's clarified product boundary: these capabilities must be possible as add-ons but must not be prerequisites for the base viewport MVP.

Update [functional-requirements-and-invariants.md](../../docs/requirements/functional-requirements-and-invariants.md) and [ICW-337](../../docs/tasks/tickets/ICW-337-external-material-inspection-readiness.md) to distinguish:

### Mandatory base viewport MVP

- Independently instantiable viewport with independent camera, actual allocated size, DPI/device scaling, navigation, and resize behavior.
- Immutable frame context shared by raster, layers, hit testing, selection, readout, and pointer conversion.
- Neutral material/source and spatial-item/annotation contracts with stable identity and revisions.
- Point selection and region selection with a public, typed notification contract; target/focus-area fitting controlled by the host.
- Session-safe source/frame publication, cancellation, attach/detach, and lifecycle semantics.
- Extensible layer registration/composition seam with deterministic order, visibility, coordinate space, clipping, invalidation, and optional hit testing.
- Shared-session tile scheduling, raw cache, budgets, and source coalescing that correctly support multiple active viewports.
- Basic raster and neutral annotation/item display; optional pixel probe with explicit raw/display value semantics.
- Deterministic tests and a consumer-style host proving at least two controls share a session safely.

### Optional add-ons / host services

- Rulers, measurement tools, profile/cross-section plots, histograms, and specialized analytics.
- Thresholding, palettes/colormaps, window/level presets, gamma, channel selection, and display-mapping UI.
- Domain-specific defect classification, sensor/camera overlays, machine geometry, reference lines, and workflow panels.
- Specialized physical-unit conversion/formatting and calibration UI.
- Host-specific synchronized navigation or selection policies.

A generic per-view display transform hook may be necessary to support different visualizations, but a specific threshold, palette, or measurement tool should not be a base-control dependency. The host supplies calibration and unit semantics; the viewport consumes neutral transforms/metadata.

The first optional add-on should prove the extensibility seam, not expand the core's required feature list. A simple measurement guide or profile extension is sufficient if it is sourced from real host data and uses the accepted frame context.

## 6. Recommended implementation sequence

Do not create duplicate ticket keys. Extend the current owners and record the acceptance criteria below under the existing work:

### Phase 0 — Confirm the consumer matrix and correct the canonical contract

- Record the now-requested multi-pane layout: top overview, bottom overview, and one or more detail panes.
- Confirm whether top/bottom are distinct source IDs/coordinate frames, which image formats/bit depths must be supported, what calibration data is supplied, and which overlays/interactions are needed at first integration.
- Amend the target MVP matrix so add-ons are optional and the mandatory base contract is explicit.
- Keep the host/layout model separate from the base control.

**Owners:** ICW-337, ICW-343; requirements registry.

### Phase 1 — Make shared session scheduling safe for multiple views

- Design the viewport-interest registry and per-view priority contribution model.
- Make materializer pinning an aggregate of active viewport registrations, not a single replaceable set.
- Add shared-key coalescing, independent mip demand, fair scheduling, hidden-pane withdrawal, and disposal semantics.
- Reproduce each current coordinator race before changing its implementation, following the 2026-12-03 council decision.

**Owners:** ICW-076, ICW-373, ICW-374, ICW-369 through ICW-376, with ICW-337 coordination.

### Phase 2 — Add frame context and cross-view navigation contracts

- Create the immutable per-view context with transforms, source/coordinate-frame identity, dimensions, DPI, and revisions.
- Expose region-change notifications and a host-driven fit/focus-area operation.
- Keep selected region, focused target, camera, selection, and display state independent per view.

**Owners:** ICW-337, ICW-338, ICW-339, ICW-313, ICW-314.

### Phase 3 — Generalize layer and source adapters without overbuilding

- Replace the assumption that a fixed enum exhaustively describes every layer with stable, typed extensibility contracts.
- Define layer order, independent visibility, coordinate space, revision/invalidation, clipping, interaction, and attach/detach rules.
- Separate raw source precision from per-view display mapping.
- Complete neutral tile/material and heterogeneous annotation adapter seams; keep sample adapters in the demo/test boundary.

**Owners:** ICW-340, ICW-343, ICW-349, ICW-076, ADR-0008.

### Phase 4 — Prove the three-pane external-host scenario

- Build the top/bottom/detail Windows consumer harness.
- Use one shared session and real shared services; do not give each control an isolated cache as a shortcut.
- Verify one source can feed several views, separate sources can coexist, and region selection can direct a detail view.
- Prove source-to-raster composition, annotations, layer ordering, pixel probes, stale rejection, resize, source switching, failure, hide/show, and close.

**Owners:** ICW-341, ICW-337, ICW-343.

### Phase 5 — Prove performance, bounded resources, and engineering gates

- Benchmark session totals and per-view frame latency under concurrent overview/detail navigation and live updates.
- Capture allocation and working-set growth, raw cache/pin state, queue age, cancellation, decode latency, WPF visual counts, and frame-surface bytes.
- Resolve the active frame-handoff decision under ICW-375 and high-count annotation work under ICW-347 using matched Windows Release evidence.
- Add deterministic race tests and semantic task/architecture gates before distributing implementation across multiple agents.

**Owners:** ICW-341, ICW-347, ICW-375, ICW-081, CI/task-validation owners.

## 7. Production acceptance matrix

| Scenario | Required observable result |
|---|---|
| Two overviews share one session | Both retain their own camera, size, and visible data. One view's interest publication cannot cancel or unpin the other view's required work. |
| Overview and defect detail request the same tile/mip | One materialization is coalesced; both views can consume the immutable resident payload. |
| Overview and detail request different mips | Each requested mip is independently keyed and correctly budgeted; no accidental reuse of the wrong resolution. |
| Top and bottom are distinct sources/coordinate frames | IDs, transforms, calibration, tile bounds, and readout remain source-qualified; no cross-surface overlay or pixel contamination. |
| Overview region selects detail target | Typed event/state reaches the host; detail fits target with its own camera; overview remains unchanged. |
| Detail viewport resized or hidden | Only that view's frame/mip/interest is recalculated or withdrawn; other views do not reset. |
| Custom overlay attached to one view | It uses the correct frame context, order, clipping, revision, and dispatcher; other views are unaffected unless explicitly configured. |
| Layer/source revision superseded | No stale raster, overlay, hit test, selection, or pixel probe becomes visible. |
| Provider delayed, failed, or canceled | Other views remain responsive; resources/reservations are released exactly once; recovery is observable and deterministic. |
| One view closes during shared work | Only its subscriptions and interests are removed; shared work remains while any other view needs it; final session shutdown disposes once. |
| Sustained multi-pane operation | Bounded queues, memory, cache, frame surfaces, and WPF visuals; no unbounded work or working-set growth. Metrics are recorded per view and for the session. |
| Clean checkout and agent handoff | CI reproduces focused behavior and boundary tests; tracker/handoff identifies evidence and unresolved work accurately. |

## 8. Existing task ownership and explicit non-goals

This audit does not recommend a duplicate feature-ticket family:

- **ICW-337** owns the external material inspection readiness matrix and integration contract.
- **ICW-076 / ICW-373 / ICW-374** own tile source/materialization, viewport interest publication, and invalid interest-set semantics.
- **ICW-338 / ICW-339 / ICW-340** own immutable frame/payload ownership, identity, and layer-plan publication.
- **ICW-341** owns external-host parity, compositor proof, and WPF runtime stress. Extend it with shared-session multi-control tests.
- **ICW-343 / ICW-349** own neutral material/annotation adapters and removal of sample-specific host responsibilities.
- **ICW-313 / ICW-314** own interaction options and selection/region behavior.
- **ICW-347** owns high-count annotation/overlay scalability.
- **ICW-369 through ICW-376** own the currently proposed coordinator/coalescer correctness findings; reproduce deterministically before implementing, per council guidance.
- **ICW-375** owns the active frame handoff/bitmap-copy decision.
- **ICW-081** owns task/audit corpus reconciliation and semantic governance follow-through.

Do not add the following to the base control merely to satisfy this audit:

- A built-in top/bottom material concept or a fixed number of panes.
- A docking/splitter layout system.
- Specific defect classification, sensor/camera geometry, or machine workflows.
- Mandatory rulers, plots, measurement widgets, or a mandatory palette UI.
- A generalized plugin marketplace/framework or arbitrary runtime code loading.
- Per-viewport copies of raw tile caches or unbounded independent worker pools.

## 9. Confidence and open questions

| Question / conclusion | Confidence | What would change it |
|---|---:|---|
| Current coordinator and materializer APIs are single-interest/single-pin-set, and unsafe as a shared multi-view registry | 100% | A new aggregate registration implementation plus shared-session integration tests. |
| Current app host and renderer orchestrate one viewport | 100% | A multi-control host and render pipeline with verified independent view state. |
| Latest TIFF/materializer/compositor proof is valid for its deterministic Gray8 fixture | 100% | It already verifies exact fixture pixels; broader provider claims require separate evidence. |
| Current material payload is Gray8-only | 100% | Explicit pixel-format/stride/channel contract and preserving format-specific tests. |
| Region-to-detail interaction is not available through a public typed contract | 100% | Public notification/focus API and consumer-host behavior test. |
| Layer extensibility is insufficient for independent layer lifecycle/state | 99% | A neutral layer registration/renderer contract with attach/detach/invalidation tests. |
| Multi-viewport runtime performance is unproven | 100% | Matched Windows Release workload and measured per-view/session results. |

Open consumer decisions:

1. Are top and bottom views separate source sessions, separate coordinate frames within one session, or two projections of one dataset?
2. Which source formats and precisions must the first integration preserve: Gray8 only, Gray16, RGB/BGRA, multiple channels, or floating-point?
3. Which coordinate/calibration transforms and physical units are supplied by the acquisition system?
4. Which panes should follow selected ROI/defect by default, and which should remain pinned to an independent target?
5. What realistic image sizes, update rates, annotation densities, active pane counts, memory ceilings, and latency budgets define acceptance?

The top/bottom/detail workflow is now a valid product-level target because it was explicitly requested. The exact acquisition formats, calibration model, workload, and numerical performance thresholds still need consumer evidence.

## 10. Source references at the fixed point

- [Previous external production-readiness synthesis](./external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md)
- [Previous viewport-MVP and agentic-readiness audit](./viewport-mvp-multi-viewport-and-agentic-readiness-audit-26-12-02-22-37-43.md)
- [Viewport council review](./council-review-viewport-mvp-26-12-02-22-37-30.md)
- [Production-readiness council review](./council-review-production-readiness-26-12-02-23-37-25.md)
- [Next-sprint council review](./council-review-next-sprint-26-12-03.md)
- [ICW-337 readiness ticket](../tasks/tickets/ICW-337-external-material-inspection-readiness.md)
- [ICW-341 external-host evidence ticket](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-343 adapter ticket](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md)
- [ICW-349 host-surface extraction ticket](../tasks/tickets/ICW-349-demo-canvas-host-surface-extraction.md)
- [ICW-347 annotation scalability ticket](../tasks/tickets/ICW-347-annotation-overlay-scalability-and-removal-gate.md)
- [Requirements registry](../requirements/functional-requirements-and-invariants.md)
- [ADR-0007 reusable component boundary](../ADR/0007-canvas-reusable-component-boundary.md)
- [ADR-0008 external material and annotation adapters](../ADR/0008-external-material-and-annotation-adapters.md)
- [Tile coordinator interest publication](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs)
- [Materializer cache pinning](../../src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs)
- [Frame context and projection](../../src/InfiniteCanvas.Controls/CanvasFrame.cs)
- [Region selection](../../src/InfiniteCanvas.Controls/CanvasControl.Region.cs)
- [Overlay slots](../../src/InfiniteCanvas.Controls/CanvasControl.Overlays.cs)
- [Sample host composition and render orchestration](../../src/InfiniteCanvas.App/MainWindow.xaml.cs)
- [Single control in sample layout](../../src/InfiniteCanvas.App/MainWindow.xaml)
- [Encoded material adapter](../../src/InfiniteCanvas.Rendering/EncodedImageTileSource.Windows.cs)
- [External material/compositor tests](../../tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs)
- [Windows CI workflow](../../.github/workflows/ci.yml)
- [Latest successful CI run](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47056256812)

---

**Conclusion:** Build the viewport engine around a shared inspection session and independently configured views. The immediate critical work is multi-viewport interest/pinning aggregation, a single immutable per-view frame context, public region/focus coordination, and a neutral layer/source extension boundary. Prove those contracts in a three-pane consumer harness before claiming multi-viewport readiness or expanding domain-specific features.
