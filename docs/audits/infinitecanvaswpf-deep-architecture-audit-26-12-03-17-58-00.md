# InfiniteCanvasWPF — Deep Architecture and Correctness Audit

- **Audit ID (SHA-256 of canonical audit identity):** bfa1a63def2e56451a551b578569b01a11ff4bf88abb0e3b215d545741b7bf53
- **Date:** 2026-12-03 America/Chicago
- **Audited code fixed point:** 4c26ccc6365cd84387e02ddaf8e69f2c87d23244
- **Repository main at review:** f5d670c039b194c0f2fdcf446d6f18a49eb46ec0
- **Mode:** Full architecture survey + source-level correctness/security review; prior findings deduplicated by mechanism
- **Changes:** Report and task records only; no application code changed

## 1. Executive decision brief

### Overall assessment

The repository has a sound foundation: Core contracts, WPF Controls, Rendering, Spatial, ViewModels, and a demo App are separated; frame/session identity is explicit; tile work is bounded; and a second consumer-host test proves the control can be hosted outside the demo. This is not a repo-wide architectural collapse. Preserve the useful modules and avoid speculative interface proliferation.

The remaining architectural friction is concentrated in **scene/session lifecycle and frame orchestration in the demo host**. MainWindow.xaml.cs is 1,708 lines and coordinates source selection, camera capture, spatial queries, viewport interest, tile admission, cache reads, buffer lifecycle, raster generation, stale-frame checks, publication, and diagnostics. The nested GeneratedView independently owns tile/index state while mutating host-owned tile-source and geometry maps. This is the clearest locality problem and is already covered by ICW-349 and ICW-385; do not create a competing extraction ticket.

The Matt Pocock architecture discipline applied here: module, interface, depth, seam, adapter, leverage, locality; use the deletion test; treat the interface as the test surface; require actual variation before creating a seam. This is a survey, not a refactor, and interfaces are deliberately not designed before a candidate is selected. Sources: [improve-codebase-architecture](https://github.com/mattpocock/skills/blob/main/skills/engineering/improve-codebase-architecture/SKILL.md), [codebase-design](https://github.com/mattpocock/skills/blob/main/skills/engineering/codebase-design/SKILL.md).

### Executive findings

| ID | Finding | Category | Priority / strength | Confidence |
|---|---|---|---|---:|
| C-01 | Scene/session state is split between host and generated feeds | Architecture / locality | P2 · Strong | 97% |
| C-02 | Render request inputs and freshness are a data clump across capture, worker, and publish | Architecture / correctness | P1-P2 · Strong | 98% |
| C-03 | Host render orchestration owns too many ordering/lifecycle decisions | Architecture / leverage | P2 · Strong | 96% |
| C-04 | Existing reusable-control seam is justified; avoid interface proliferation | Architecture restraint | Strong | 95% |
| C-05 | Extensible per-view layer lifecycle is a real seam; ICW-384 should define it before expansion | Architecture | P2 · Worth exploring | 94% |
| B-01 | Render sequence wraps as signed 32-bit counter and can permanently reject newer frames | Correctness | P2 | 99% |
| B-02 | Camera pan/zoom can store Infinity/NaN after finite inputs overflow | Core robustness | P2 | 98% |
| B-03 | CanvasLayerPlan accepts incomplete plans, while IsVisible throws for missing entries | Contract | P2 | 99% |
| B-04 | Cache diagnostic ResidentCount ignores source identity and case-sensitive key semantics | Diagnostics | P3 | 95% |
| S-01 | Current CI is green; recent failures were audit whitespace, not code/build failures | CI | No current blocker | 100% |

### Recommended order

1. Fix B-01 through B-03 with focused Core/contract tests.
2. Use ICW-382 as the one decision point for immutable render/frame context; do not add another freshness abstraction.
3. Advance ICW-349/385 toward locally owned scene-session lifecycle, retaining shared cache/coordinator where intended.
4. Deepen the host render workflow only after the captured frame context is agreed. Extract behavior, not a forwarding facade.
5. Improve deterministic behavior tests and agentic gates under ICW-386.

## 2. Scope, evidence, and limitations

GitHub's recursive tree and commit comparison show 19 commits after the code fixed point, all documentation/task artifacts; application source and tests are unchanged since the prior source audit. This pass re-read architecture-relevant contracts and call paths, searched for additional mechanisms, and de-duplicated the prior audit set.

Inspected: DesignDoc, README, ADR-0004/0006/0007/0008, requirements, active tracker/task log, ICW-078/349/382 and recent deep-dive/synthesis reports; MainWindow render/live paths and GeneratedView; Core camera/frame/source contracts; materializer/coordinator/interest registry; CanvasControl publication/annotations; CI workflow and pinned FastNoise installer.

**Validation boundary:** GitHub source/commit/CI review only. A local clone could not be established because container DNS/network access was unavailable. I did not run a local WPF process or reproduce timing scenarios. The new numeric and layer-plan findings are source-proven; their focused tests remain required. Confidence is evidence quality, not incident frequency.

## 3. Architecture survey — Standards / design axis

### C-01 — Deepen scene-session ownership instead of distributing mutable scene state

**Strength:** Strong · **P2** · **97%** · Existing owner: ICW-349 (In Progress), ICW-385 (Proposed), transactional regeneration ticket.

MainWindow implements ICanvasSceneSource and owns the primary live index, tile list/source, tile-bounds map, scene bounds/revisions, live-row queue, material reports, and render coordination. GeneratedView is a second ICanvasSceneSource nested in MainWindow.Views.cs; it owns tiles, index, pending defects, and publication state, but directly mutates the owner's tile source and geometry map. Its bounds and identity revisions derive from the owner.

The scene concept has no single place where lifecycle invariants are stated. A change to source identity, generated rows, index publication, tile registration, or reset requires understanding several host-owned collections and the nested feed. The issue is not file length alone; related state transitions lack locality.

**Deepening candidate:** advance ICW-349 toward an app-internal scene-session module that owns primary/generated scene instances and mutation lifecycle. The window keeps UI policy. Keep session-wide cache/coordinator shared where requirements call for it; qualify source/feed state and reset it through one owner.

**Deletion test:** deleting this module pushes tile/index/revision/reset complexity back into MainWindow, GeneratedView, and future feeds; complexity concentrates behind the candidate module. Pass.

**Leverage/testability:** test regeneration commit/rollback, feed catch-up/reset, source registration and revision publication without a WPF window. Avoid turning this into a speculative plugin framework; two concrete scene-source implementations already exist.

Evidence: [MainWindow ownership/render orchestration](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L20-L75), [render path](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L556-L725), [GeneratedView owns feed state and mutates owner maps](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.Views.cs#L89-L155), [scene contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/ICanvasSceneSource.cs).

### C-02 — Make the captured render request the locality and freshness unit

**Strength:** Strong · **P1/P2** · **98%** · Existing owner: ICW-382, ICW-078 residual review, ICW-386.

RenderFrameAsync independently captures camera, pixel size, source/feed, frame identity, selection, display settings, mip, visible tiles, resident payloads, and buffer state. These values cross dispatcher, Task.Run, stale-check, and publication paths. PaneFrameState is a partial cache key; CanvasFrameIdentity is a separate revision vector. Neither represents the complete captured render state.

This is a data clump with correctness impact: the prior camera-input stale-frame issue and pane freshness complexity share the same missing locality.

**Candidate:** ICW-382 should define one immutable per-view render/frame context that captures request semantics and publication identity. Keep host-specific sample policy out of Core. Do not create a second scheduler or parallel epoch mechanism.

**Deletion test:** without the context, callers recapture and compare camera, dimensions, source, revisions, and layer settings independently. Complexity spreads across host/control/overlays. Pass.

**Leverage/testability:** block a worker deterministically, mutate camera/source/layer state, release it, and prove its captured context cannot publish. Reduce test setup and agent mental load.

Evidence: [capture-to-publication path](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L572-L725), [partial pane state](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L45-L57), [frame identity](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs).

### C-03 — Deepen the render workflow; do not merely split MainWindow into partial files

**Strength:** Strong · **P2** · **96%** · Existing owner: ICW-349 / ICW-386.

RenderFrameAsync handles source catch-up, request capture, tile geometry/interest, cache admission, scratch buffer allocation, worker rasterization, frozen snapshot copying, stale rejection, publication, cache/UI diagnostics, and pixelometer refresh. It is an application-specific workflow with multiple exit and cleanup conditions.

**Candidate:** after C-02, make the render workflow a cohesive module whose caller requests a frame and receives a terminal outcome (published, superseded, unavailable, failed). Keep demo status text/counters/settings outside. First verify whether an external host should share this workflow.

**Deletion test:** deleting it leaves every caller responsible for ordering cache admission, buffer lifetime, worker completion, stale checks, and publication. Pass.

**Guardrail:** do not add a pass-through RenderService. Extract only if it owns the lifecycle invariant and can be tested without MainWindow.

Evidence: [RenderPanesAsync / RenderFrameAsync](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L556-L725).

### C-04 — Preserve the reusable-control seam; avoid interface proliferation

**Strength:** Strong · **95%**

The Core / Controls / Rendering / Spatial / ViewModels / App split is directionally sound and supported by ADR-0007 and the external consumer-host test. ICanvasSceneSource is not an obvious shallow interface: it hides host query/index/source details behind a small stable surface, and two concrete source implementations exist. ICanvasProviderSet/visual provider represent actual host variation.

Deleting the current source seam would make the reusable control depend on concrete host types or force each consumer to recreate source handling. Keep it. Do not split ICanvasSceneSource solely because it has several methods; the methods form a coherent scene/read/refresh contract. The missing complete frame context is a higher-value concern than adding narrower interfaces.

Evidence: [ADR-0007](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/ADR/0007-canvas-reusable-component-boundary.md), [source contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/ICanvasSceneSource.cs), [consumer-host test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs).

### C-05 — Layer lifecycle is a real seam; ICW-384 should define it before expansion

**Strength:** Worth exploring · **P2** · **94%** · Existing owner: ICW-384.

The host uses two overlay slots (BackgroundOverlay/ForegroundOverlay); the demo combines several visuals in a Grid and attaches the tile grid only to the primary pane. CanvasLayerKind/CanvasLayerPlan describe visibility/revision but do not define a per-view attach/detach lifecycle, hit-testing, or coordinate-space policy.

The seam is justified by actual overlay types and per-pane needs. Define ownership, order, coordinate space, revision invalidation, and disposal under ICW-384. Do not build a generic plugin registry.

Evidence: [overlay slots](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Controls/CanvasControl.Overlays.cs), [pane overlay composition](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.Panes.cs), [layer plan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs).

## 4. Correctness and contract findings — Spec axis

### B-01 — Render sequence can wrap and permanently reject current frames

**P2 · 99% · New ICW-388; extend ICW-078 acceptance**

RenderRequestTracker stores an int and increments with Interlocked.Increment. Frame identity declares long RenderSequence, but receives the signed 32-bit tracker value. MainWindow increments once at request start and again on publication. After int wrap, CanReplace's monotonic comparison rejects the negative sequence against the previous positive identity. Fresh frames can then be treated as stale until another identity/revision path resets comparison.

At a sustained 60 published frames/sec, two increments/frame imply wrap in about 207 days of continuous operation. This is a long-running production robustness issue, not an immediate UI failure.

**Fix:** use a 64-bit sequence end-to-end; do not narrow long identity into int. Define overflow policy.

**Test:** seed the counter near the signed boundary, render/publish across it, and prove the newest frame remains accepted. Test source/session replacement separately.

Evidence: [tracker](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/RenderRequestTracker.cs), [monotonic identity comparison](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs#L25-L45), [tracker request increment](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L594-L595), [completion increment](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L714-L725).

### B-02 — CameraTransform can store non-finite state after valid finite inputs

**P2 · 98% · New ICW-389**

Pan rejects non-finite deltas but does not validate state.Offset + delta. Zoom validates scale/origin and resulting scales but not resulting offsets. Finite doubles can overflow during addition/multiplication and poison internal state with Infinity/NaN. Later GetViewportBounds constructs SpatialBounds, which rejects non-finite coordinates; downstream navigation/rendering fails rather than treating the operation as rejected.

**Fix:** compute candidate state first; reject without publishing if any scale/offset or projected bounds are non-finite. Apply consistently to ClampToBounds and preserve previous state on rejection.

**Tests:** finite delta causing pan overflow; finite zoom causing offset overflow while scale remains legal; verify failure and unchanged finite state; bounds near supported numeric extremes.

Evidence: [Pan](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CameraTransform.cs#L46-L63), [Zoom](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CameraTransform.cs#L70-L101), [viewport validation](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CameraTransform.cs#L112-L133), [SpatialBounds finite invariant](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/SpatialBounds.cs#L5-L25).

### B-03 — CanvasLayerPlan accepts values its lookup contract cannot consume

**P2 · 99% · Extend ICW-384**

Constructor validates non-empty, sorted, non-duplicate descriptors but not completeness. IsVisible uses First and throws when a validly constructed partial plan omits a requested kind. The consumer-host test expects the default plan to include every enum member, suggesting completeness is intended.

**Fix:** either require every CanvasLayerKind at construction (and report the missing kind), or define missing-layer semantics and make lookup safe. Do not leave the accepted partial plan/throwing lookup implicit.

**Tests:** missing middle/final layer; duplicate/order checks; all enum kinds.

Evidence: [constructor and lookup](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs), [consumer test](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs).

### B-04 — Cache diagnostic ResidentCount drops source identity and case distinctions

**P3 · 95% · Report-only**

GetDiagnosticsSnapshot derives ResidentCount from distinct TileId using OrdinalIgnoreCase. Actual cache identity includes SourceId, TileId, ContentRevision, and MipLevel. Two source-qualified tiles with the same name—or identifiers differing only by case—are collapsed in the summary although ResidentVariants preserves their distinct keys. This makes the headline metric inconsistent for multi-source hosts.

**Fix:** define whether ResidentCount means resident variants or source-qualified logical tiles; derive it from the appropriate identity tuple and expose variant count separately if needed.

**Test:** two source IDs with same TileId and one case-distinct ID; assert documented counts.

Evidence: [diagnostic count](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs), [cache key](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs).

## 5. CI, security, and agentic readiness

### CI status

Latest main run [47184283192](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47184283192) completed successfully: quality-gates and build-and-test both green. Two recent runs [47184221592](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47184221592) and [47175168918](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47175168918) failed only Check whitespace; the later report cleanup fixed the issue. No active CI failure was found, so I made no unnecessary workflow change.

### CI hardening recommendations

- Explicitly declare least-privilege workflow token permissions. Current workflow does not set permissions; checkout/build needs read-only repository access. Set contents: read, no write scopes.
- Add concurrency cancellation for superseded main/PR runs to reduce queue time.
- Keep the pinned FastNoise installer: it pins the release URL and validates archive and DLL SHA-256, and copies through a temporary destination. Do not replace with unpinned latest downloads.
- Keep whitespace checking. Consider bounded Markdown/link validation only if it does not make the feedback loop slow.
- Keep quality gates parallel to build/test.

### Security

No exploitable vulnerability was established in the reviewed paths. No remote request handler/authentication surface was identified in this local WPF application scope. Pinned native artifact hashes are a positive supply-chain control. Missing explicit workflow token permissions is hardening, not evidence of compromise.

### Agentic gates

ICW-386 is the correct owner. Highest value: deterministic control of worker/lifecycle boundaries, behavior tests instead of brittle source-text wiring checks, and validation of task/report links and acceptance evidence. Prefer a few high-leverage checks over a large static policy suite.

## 6. Prior findings reconciled — not reissued

- Transactional regeneration/rollback: ICW-P0-TRANSACTIONAL-REGEN.
- Camera-input stale-frame race / residual ICW-078: ICW-078, ICW-382, ICW-386.
- Follow Live explicit pause and keyboard/manual navigation: ICW-387 / ICW-379.
- Pane render fault isolation, materialization retry/backoff, global resident invalidation, unbounded live metadata: previous audit N-04/N-05/N-09/N-10; still require tests/policy.
- Non-primary layer defaults and tile-grid resize cache: previous N-07/N-08; ICW-384.
- Coordinator disposal, claimant lock cycle, pre-entry cleanup, coalescer retirement, interest snapshot: synthesis and ICW-369–374.
- Live append atomicity: ICW-368.
- Snapshot-copy vs zero-copy ADR drift: ICW-375; runtime cost remains unmeasured.

## 7. Priority and task disposition

| Order | Work | Owner | Why |
|---|---|---|---|
| 1 | Non-wrapping render sequence | ICW-388 new; revisit ICW-078 | Avoid long-run stale-frame lockout |
| 2 | Finite camera state invariant | ICW-389 new | Core math contract |
| 3 | Complete/missing layer-plan semantics | ICW-384 | Public contract |
| 4 | Scene-session ownership | ICW-349 / 385 | Highest locality/leverage |
| 5 | Immutable frame context | ICW-382 | Centralize render correctness |
| 6 | Render workflow deepening and test seam | ICW-349 / 386 | Reduce orchestration spread |
| 7 | Correct cache diagnostic identity count | Report-only P3 | Accurate multi-source telemetry |
| 8 | CI permissions/concurrency | Hardening | No failing gate |

## 8. Assumptions and open questions

**Assumptions**
- 4c26ccc is the code fixed point; comparison through main confirms no app source/test changes.
- Shared tile cache/coordinator is intentional for panes within one inspection session; per-feed scene data remains distinct.
- LayerPlan is intended to describe all enum layers, supported by the consumer-host test.
- Render sequence is monotonic for a source/control lifetime, not intended to wrap.
- Core camera math must preserve finite state or reject unrepresentable operations.

**Open questions**
1. Should ResidentCount mean variants or source-qualified logical tiles? The current field and implementation do not say.
2. Should layer plans be complete, or should missing layers have a default visibility?
3. What numeric world-coordinate range is supported? Encode it if narrower than finite double.
4. Which second external host should reuse the full render workflow? The consumer test hosts the control but manually builds frames.
5. Is reusable scene-session orchestration an explicit near-term product requirement or remains demo-internal? ICW-349 should record the choice.

## 9. Source ledger

- [MainWindow render and pane orchestration](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.xaml.cs)
- [GeneratedView lifecycle](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.App/MainWindow.Views.cs)
- [Scene source contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/ICanvasSceneSource.cs)
- [Frame identity/layers](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CanvasFrameIdentity.cs)
- [CameraTransform](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/CameraTransform.cs)
- [RenderRequestTracker](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Core/RenderRequestTracker.cs)
- [Materializer/cache diagnostics](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Rendering/BackgroundTileMaterializer.cs)
- [Cache identity contract](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs)
- [CI workflow](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/.github/workflows/ci.yml)
- [Pinned native installer](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/scripts/Install-FastNoiseNative.ps1)
- [ICW-349](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/tasks/tickets/ICW-349-demo-canvas-host-surface-extraction.md)
- [ICW-382](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/tasks/tickets/ICW-382-immutable-per-view-frame-context.md)
- [ICW-386](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/tasks/tickets/ICW-386-agentic-viewport-test-gates.md)
- [ICW-384](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/tasks/tickets/ICW-384-extensible-viewport-layer-lifecycle.md)
- [Prior deep bug audit](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/f5d670c039b194c0f2fdcf446d6f18a49eb46ec0/docs/audits/infinitecanvaswpf-next-round-deep-bug-audit-26-12-03-13-15-29.md)

**End summary:** 5 architecture candidates/conclusions; 4 source-backed correctness/contract findings; CI currently green; no exploit demonstrated.
