# InfiniteCanvasWPF — Deep-Dive Peer Audit

**Report ID (SHA-256 metadata identity):** `5d5bea70aecfd3042de1d11d4b01b85f36aa59d0d794d98f6aac4915cf60d761`  
**Repository:** TheMasonX/InfiniteCanvasWPF  
**Branch:** `main` (only branch observed; branch protection enabled)  
**Fixed point:** `af021eda3780d178955c9b8cc974c80c9c811bf0` — Decouple live material travel from the display update interval  
**Audit time:** 2026-12-02 21:47:07 America/Chicago  
**Mode:** Read-only source, history, CI-log, task/ADR, and prior-audit review. This report itself is the only requested repository write.

## 1. Executive summary

This pass independently re-checked the earlier agent's findings against the current `main` tree and traced several adjacent paths. The earlier report was a useful lead list, but some claims had become stale and some concurrency risks were not fully resolved.

### Highest-priority results

1. **The current CI build is blocked by a missing native FastNoise DLL.** The latest run, [47028933279](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47028933279), completes checkout of the recursive C# bindings submodule and restore, then fails the Release solution build with MSB3030 for `inc/FastNoise2/bin/FastNoise.dll`. The test steps are not reached. This is a confirmed build blocker, not a speculative submodule problem. The existing ICW-129 scope already includes the native DLL; ICW-335 only fixed managed submodule checkout.

2. **The newest live-material catch-up path can expose a partially committed row batch.** AppendLiveRowAsync mutates several scene-owned collections inside its multi-row loop, but updates scene bounds, spatial index, revisions, and notifies consumers only after the entire loop finishes. If a later row fails or live mode is disabled while a later row is being generated, earlier rows remain inserted without the matching scene publication. This is conditional on the multi-row catch-up path and has no live-append regression test.

3. **TileWorkCoordinator.Dispose is not safe against concurrent Request and is not idempotent.** It calls CancelAll, releases the coordinator lock, cancels/disposes its CTS, and only then marks the coordinator disposed. A concurrent Request can enter that gap. A work item can be counted active before its Task.Run delegate starts; if the scheduling token is canceled before execution, the delegate does not run its cleanup path. A second Dispose also calls Cancel on an already-disposed CTS.

4. **Claimant re-registration can deadlock with cancellation.** AddClaimant disposes the previous CancellationTokenRegistration while holding the claimant lock. The registered callback calls RemoveClaimant, which needs the same lock. CancellationTokenRegistration.Dispose waits for a callback already executing on another thread to finish. If that callback is waiting for the lock held by AddClaimant, each thread waits for the other.

5. **CoalescingAsyncAction has a lost-wakeup window at worker completion.** ProcessAsync can decide under the lock that no request remains and return. Before its Task transitions to completed, RequestAsync can set the pending bit, observe the old task as not completed, and decline to start a replacement worker. The old worker has already decided to exit, so the new request is left pending with no worker.

6. **The interest-set snapshot is read outside the lock that publishes it.** A token callback can reach ShouldCancelWhenNoClaimants from the claimant lock without holding the coordinator lock, while PublishInterestSet assigns a multi-field ViewportInterestSet under the coordinator lock. The unsynchronized struct read is not an atomic snapshot. Publishing default(ViewportInterestSet) also bypasses constructor guards and later dereferences null sets.

7. **The render handoff architecture has drifted from ADR-0004.** MainWindow now renders into a scratch factory and constructs a new WriteableBitmap snapshot per frame. It does not use FrameBufferPool; a repository search found FrameBufferPool construction in its tests, not in the active MainWindow path. ADR-0004 and CanvasFrame documentation still describe the old compositor-fenced zero-copy handoff. The copy is a plausible throughput/allocation risk at large viewport sizes, but no current runtime benchmark proves the user-visible cost.

No finding in this pass is classified P0. The immediate action is to restore a reproducible CI build, then close the live append transaction boundary and coordinator races with deterministic tests.

## 2. Scope, method, and limits

### Reviewed directly

- Current branch metadata and recursive tree at the fixed point above (693 tree entries; tree response was not truncated).
- The three commits after the earlier report's fixed point: live row append, configurable live cadence, and decoupled material speed/display cadence.
- MainWindow render orchestration, live append, shutdown, scratch-buffer publication, scene-source notification, and visible-tile lookup.
- TileWorkCoordinator request/admission, cancellation, claimant registration/removal, disposal, queue/worker termination, and reservation cleanup.
- CoalescingAsyncAction and its focused tests.
- LiveSpatialIndexService and its focused tests.
- ViewportInterestSet contract and coordinator call paths.
- FastNoise project references, CI workflow, latest failing job log, related task tickets, ADR index, ADR-0004, CanvasFrame contract, and prior audit references.

### Validation boundary

This was a static/code-and-CI audit. I did not execute a local Windows build, unit tests, an interactive WPF session, or a profiler capture. The latest GitHub Actions job fails during the solution build before its test steps. I therefore distinguish source-proven mechanisms from runtime frequency and performance impact.

The peer review is independent in the sense that I re-fetched and traced the current source rather than accepting the previous agent's conclusions. I did not use a separate human reviewer or a second agent. Coverage is deep on the high-risk paths above, not a claim that every source file and all 481-plus Markdown artifacts were read line-by-line.

## 3. Findings

| ID | Finding | Severity | Confidence | Disposition |
|---|---|---:|---:|---|
| F-01 | CI cannot build because native FastNoise.dll is not provisioned | P1 | 100% | Existing ICW-129; ICW-335 incomplete for native binary |
| F-02 | Live multi-row append can leave partially published scene state | P2 | 94% mechanism | New; extend transactional/live-ingest ownership |
| F-03 | Coordinator disposal races with new admission and throws on repeat | P2 | 96% mechanism | New/extension; add lifecycle tests |
| F-04 | Claimant registration disposal can deadlock under claimant lock | P2 | 91% mechanism | New extension to ICW-327 |
| F-05 | Coalesced render request can be lost at worker exit | P2 | 92% mechanism | Reopen/extend ICW-034 |
| F-06 | ViewportInterestSet is an unsynchronized multi-field snapshot | P2 | 91% mechanism | Existing gap; no matching active fix verified |
| F-07 | Copy-based frame publication and old zero-copy ADR disagree | P2 risk / P3 documentation | 100% drift; runtime cost unmeasured | Architecture decision/documentation update |

### F-01 — CI cannot build because native FastNoise.dll is not provisioned

**Evidence**

- The latest main-branch run is [47028933279](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47028933279), for fixed-point commit af021eda.
- Checkout uses `submodules: recursive`; the FastNoise2Bindings C# submodule was checked out at `fae174e81092f02796347e776ad89c501d2686a8`.
- Restore succeeds. The Release build then fails in both Rendering target frameworks with MSB3030: the file `inc/FastNoise2/bin/FastNoise.dll` does not exist.
- [InfiniteCanvas.Rendering.csproj](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj) links managed binding sources from `submodules/FastNoise2Bindings`, but separately declares the missing native DLL as a content item to copy.
- [InfiniteCanvas.App.csproj](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.App/InfiniteCanvas.App.csproj) also expects that same native DLL path.
- [.github/workflows/ci.yml](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9c8bb974c80c9c811bf0/.github/workflows/ci.yml) checks out submodules, restores, and builds; it has no step that builds or downloads the native DLL. The test steps occur after the failed build and are skipped.

**Correction to the previous report**

The previous report's native-DLL lead was right, but the current diagnosis is more precise: recursive checkout is working. The missing input is the native library under `inc/FastNoise2/bin`, not the two managed C# files fixed by ICW-335. ICW-335 is marked Done for managed source checkout; its acceptance evidence does not establish native DLL provisioning. ICW-129 remains In Progress and explicitly includes the native runtime DLL requirement.

I did not inspect all historical run conclusions, so this report does not repeat the previous claim that every workflow run has failed.

**Recommendation**

Keep this work under ICW-129 (and correct ICW-335's scope note if needed). Decide and document one reproducible source for the native binary: build it from a pinned native FastNoise2 source/revision in CI, or fetch a pinned verified artifact. Validate its architecture and runtime output placement. Add a pre-build validation step that fails with a targeted message if the file is absent. Then run the full workflow so the Core, Windows, benchmark, tracker, and whitespace gates actually execute.

**Impact:** current CI provides no passing build/test gate for the latest commit.  
**Confidence:** 100% for the failure and missing input; no claim is made about the frequency of past failures.

### F-02 — Live multi-row append can leave partially published scene state

**Evidence**

The newest live-cadence change is in [MainWindow.xaml.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L459-L522).

- AppendLiveRowAsync snapshots accumulated travel and computes one target bottom.
- Its while-loop can generate more than one row when accumulated travel exceeds one tile row.
- For each generated row, before the loop is complete, it immediately mutates:
  - `_tiles`
  - `_backgroundTileSource`
  - `_tileBoundsById`
  - `_arrivingDefects`
  - `_webEdges`
- Only after the loop does it subtract pending travel, drain arriving defects into the spatial index, advance scene bounds and layer revisions, update the view model/scrollbars, and raise SceneChanged.
- After each awaited row generation, the method can return if Live mode was disabled or lifetime cancellation was requested. A later row can also throw before the final publication block runs.
- The current test corpus search found no live-append regression test that injects a failure/cancellation after an earlier row in the same catch-up batch has been appended.

**Failure shape**

When one invocation owes multiple catch-up rows, row 1 can be inserted into the tile/source/edge structures. If row 2 then faults or completes after the user disables Live mode, the method returns before publishing the matching bounds, index entries, revision changes, and SceneChanged event. The method has therefore committed part of the new scene but not the scene-level transaction. The timer's error handler disables Live mode on an exception, so the mismatch can remain visible in application state until Live mode is restarted or the scene is regenerated.

This is a conditional failure mode, not a claim that it occurs on every tick. It depends on the multi-row catch-up path and an interruption after an earlier row was committed.

**Recommendation**

Make the append operation have one explicit commit boundary. Prefer staging generated rows, tile bounds, edge reports, and defects in local collections, then mutating the published scene structures only after every required row succeeds and cancellation has been checked. If the intended policy is to retain each successful row independently, then commit each row consistently across all related structures and publish a corresponding scene revision per row. Do not leave the existing hybrid of per-row mutation and end-of-loop publication.

Add a deterministic test seam for row generation. Force a two-row catch-up, fail or cancel the second row, and assert the chosen atomicity policy across tile count/source contents, bounds, spatial index, defect queue, edge reports, revisions, and SceneChanged notification. Also test disabling Live mode while the second row is in flight.

**Related work:** ICW-P0-TRANSACTIONAL-REGEN is about RegenerateSceneAsync rollback; it does not cover this live ingestion transaction. Extend it only if its ownership is deliberately broadened, otherwise give live append a dedicated tracked owner.  
**Confidence:** 94% that the state split exists; runtime occurrence and operator impact remain unmeasured.

### F-03 — TileWorkCoordinator disposal races with new admission and is not idempotent

**Evidence**

[TileWorkCoordinator.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L159-L209) checks `_disposed` under `_lock` in Request. Dispose at [line 461](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L461) performs the operations in this order:

1. Calls CancelAll.
2. Cancels `_disposeCts`.
3. Disposes `_disposeCts`.
4. Acquires `_lock` and sets `_disposed = true`.

CancelAll releases `_lock` before Dispose marks the coordinator disposed. Request can therefore acquire the lock in that gap and admit new work. StartWorkItem increments `_activeCount`, then schedules the worker with `Task.Run(..., _disposeCts.Token)`. If that scheduling token is canceled before the delegate starts, the delegate is not entered and HandleWorkStopped is never reached for that item. Its active count and reservation cleanup can be stranded. A request racing later in the sequence can instead encounter an already-disposed CTS while creating its linked token or reading the scheduling token.

A second sequential Dispose calls `_disposeCts.Cancel()` after the source has already been disposed and throws ObjectDisposedException. The existing Request_AfterDispose test covers only a request after completed disposal; it does not cover concurrent admission or repeated disposal.

**Recommendation**

Close admission and transition lifecycle state atomically under the coordinator lock before cancellation/disposal begins. Use one idempotent disposal transition. Ensure every admitted item has a terminal cleanup path even when the scheduling token prevents the worker delegate from starting; do not rely exclusively on a delegate body that might never execute. Add tests for double Dispose, Request racing Dispose at a controlled barrier, and reservation/active-count balance when cancellation occurs before worker start.

**Application-path caveat:** MainWindow shutdown currently stops its timers, cancels lifetime work, awaits the render action and generation gate, and then disposes the coordinator. That ordering reduces the likelihood of the race through this one host. It does not make the public coordinator lifecycle safe for concurrent callers.

**Confidence:** 96% for the ordering and race window; actual incidence depends on concurrent caller timing.

### F-04 — Claimant re-registration can deadlock with cancellation

**Evidence**

[TileWorkCoordinator.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L874-L989) shows:

- AddClaimant holds `_claimantLock`.
- In the re-coalesce branch it calls `existing.Registration?.Dispose()` while still holding that lock.
- The registration callback is `RemoveClaimant(claimantId)`.
- RemoveClaimant must acquire the same `_claimantLock` before it can remove the claimant.

Microsoft documents that CancellationTokenRegistration.Dispose returns only after an executing callback has finished (except for the callback unregistering itself). See [CancellationTokenRegistration.Dispose](https://learn.microsoft.com/en-us/dotnet/api/system.threading.cancellationtokenregistration.dispose?view=net-10.0).

**Deadlock interleaving**

1. Thread A begins the cancellation callback and attempts to enter RemoveClaimant.
2. Thread B enters AddClaimant first and acquires `_claimantLock`.
3. Thread B calls Dispose on the old registration and waits for the executing callback.
4. Thread A is waiting for `_claimantLock`, which Thread B holds.

Neither thread can make progress. This is not the already-canceled synchronous-registration case handled by ICW-320; it is a cross-thread callback/disposal interleaving in the re-coalesce path added/hardened by ICW-327.

The normal MainWindow path usually manipulates frame tokens on the UI thread, which lowers exposure there. The coordinator is not restricted to UI-thread callers, and its callbacks are explicitly documented as running on an unknown thread.

**Recommendation**

Do not synchronously dispose a CancellationTokenRegistration while holding the lock that its callback needs. Capture and swap/remove the registration under the lock, release the lock, then unregister/dispose outside it while preserving the claimant's identity and replacement-token semantics. Add a barrier-driven test that pauses the callback before it acquires the claimant lock while another thread re-coalesces the same claimant. Assert both operations complete and only the newest token controls cancellation.

**Confidence:** 91% for the deadlock interleaving, based on direct lock and callback paths plus the documented Dispose contract.

### F-05 — CoalescingAsyncAction can lose a request as its worker exits

**Evidence**

[CoalescingAsyncAction.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L22-L90):

- RequestAsync sets `_requested = true`.
- It starts ProcessAsync only when `_processingTask` is null or reports IsCompleted.
- ProcessAsync acquires the same lock, sees `!_requested`, and returns.

There is an interval after ProcessAsync has made its final `!_requested` decision and released the lock but before its Task has transitioned to IsCompleted. A RequestAsync entering in that interval sets `_requested = true`, sees the existing task as incomplete, and returns that task without starting a new worker. The old worker has already decided to exit, so no loop iteration consumes the new request.

The current CoalescingAsyncActionTests cover requests while the action is executing, follow-up after a handled fault, disposal after a handled fault, and cancellation on disposal. They do not force the worker-exit/request interleaving.

**Recommendation**

Do not use Task.IsCompleted as the ownership/availability test for the worker slot. Under the same lock, make worker retirement and pending-request handoff one atomic protocol: either the exiting worker consumes the pending bit or it relinquishes the slot and starts/permits a replacement. Add a deterministic completion-boundary test with a test seam/barrier; avoid relying on stress sleeps to hit this narrow race.

The race is an extension to ICW-034. That ticket's fault-handling/follow-up behavior is delivered, but its current tests do not prove the final worker-exit boundary.

**Confidence:** 92% for the lost-wakeup interleaving; no runtime reproduction was run.

### F-06 — ViewportInterestSet is not safely published to token callbacks

**Evidence**

- [BackgroundTileContracts.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs#L247-L340) defines ViewportInterestSet as a multi-field readonly record struct containing two set references, optional scalar scheduling fields, and a delegate.
- TileWorkCoordinator stores it in a mutable value field, assigns it in PublishInterestSet under `_lock`, and uses it in ShouldCancelWhenNoClaimants.
- AddClaimant registers a token callback that invokes the nested TileWorkItem.RemoveClaimant. That method can invoke ShouldCancelWhenNoClaimants while holding the claimant lock but without acquiring the coordinator lock.
- The writer therefore has a lock that the callback reader does not share. Struct reads/writes larger than the platform's guaranteed atomic scalar sizes are not guaranteed to be an indivisible snapshot.

A mixed/stale read can misclassify whether a tile is still in the interest set and therefore alter the no-flash cancellation policy. A torn or invalid reference read can also cause a null dereference.

There is a second, deterministic contract hole: PublishInterestSet accepts a default(ViewportInterestSet) value. default bypasses the constructors' null checks; the later Contains/IsVisible calls dereference VisibleKeys/PrefetchKeys and can throw.

**Recommendation**

Publish an immutable reference-type interest snapshot with Interlocked.Exchange/Volatile.Read (including both sets and scheduling context in one immutable object), so callbacks can read a coherent snapshot without reversing the coordinator/claimant lock order. Reject default/invalid state at the PublishInterestSet boundary or redesign the type so an empty default is valid. Add tests for default publication and concurrent set replacement with token cancellation.

**Confidence:** 91% for the unsynchronized read/write and invalid-default path. Actual wrong cancellation outcomes are timing-dependent.

### F-07 — Copy-based frame publication is not reflected in the zero-copy ADR

**Evidence**

- MainWindow's current render path draws into `_scratchBuffer`, then constructs `new WriteableBitmap(bitmap)` and freezes the snapshot before publication: [MainWindow.xaml.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L45-L46) and [line 731](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.App/MainWindow.xaml.cs#L731).
- MainWindow does not acquire/publish through FrameBufferPool in this current path. A repository search for FrameBufferPool construction found the test suite's construction site; production MainWindow instead uses the scratch buffer plus snapshot copy.
- [FrameBufferPool.Windows.cs](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs) and FrameBufferPoolTests still exist, but the tests now exercise a pool that is not the active host render path.
- [ADR-0004](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/docs/ADR/0004-zero-copy-buffer-lifecycle-and-handoff-policy.md) is marked Accepted in its header but says in its body that it remains Proposed; it also describes MainWindow using the two-pass FrameBufferPool composition fence. The ADR index lists ADR-0004 as Proposed.
- CanvasFrame's XML documentation still describes the zero-copy buffer handoff as intact.

**Impact and uncertainty**

The snapshot copy may be a deliberate safety simplification: after the WriteableBitmap copy completes, the scratch section can be reused without relying on WPF compositor timing. This may be the correct trade-off. It is nevertheless no longer the zero-copy presentation architecture described by ADR-0004. At the 4096×4096 viewport clamp and BGRA32 storage, the destination snapshot is approximately 64 MiB per frame; at 60 frames/second that is roughly 3.75 GiB/s of destination writes alone. This is a ceiling calculation, not a measured application result. Actual cost depends on viewport size, frame rate, WPF implementation, and memory behavior.

**Recommendation**

Make an explicit decision: retain the snapshot-copy path and rewrite ADR-0004, CanvasFrame documentation, and obsolete pool tests/code to describe and validate the actual safety/performance contract; or restore a production compositor-fenced pool and test the real MainWindow handoff. Do not keep a zero-copy ADR, a copy-based runtime, and tests for an unused pool as if they prove the same contract. Capture an A/B benchmark at representative and maximum viewport dimensions before treating the copy as a performance regression.

**Confidence:** 100% for the code/documentation mismatch; performance impact is unmeasured.

## 4. Peer review of the previous agent's findings

| Earlier finding | Current disposition | Independent review |
|---|---|---|
| F-01 CI red / missing FastNoise DLL | **Confirmed, narrowed** | Latest run conclusively fails for the native DLL. Recursive managed-submodule checkout succeeds. I did not verify the claim that every historical run failed. |
| F-02 ADR-0004 vs current render implementation | **Confirmed, updated** | Current runtime takes a WriteableBitmap snapshot; MainWindow no longer uses the FrameBufferPool path described by the ADR. Copy cost is unmeasured. |
| F-03 _interestSet data race | **Confirmed** | The token callback can read through ShouldCancelWhenNoClaimants without the coordinator lock. |
| F-04 CoalescingAsyncAction lost wakeup | **Confirmed** | The Task.IsCompleted exit window remains. Existing tests do not target it. |
| F-05 coordinator Dispose not idempotent / race | **Confirmed** | Dispose order leaves admission open until after CTS cancel/dispose and repeated Dispose reaches a disposed CTS. |
| F-06 cache eviction is not LRU | **Known open design issue** | First-eligible dictionary eviction is not recency-based. ICW-305 is Proposed; do not duplicate it without deciding whether LRU is actually required. |
| F-07 no DPI handling | **Confirmed but already tracked** | ICW-005 remains To Do. Treat as planned work, not a new finding. |
| F-08 O(all tiles) frame scans | **Refuted in the stated form** | Current GetVisibleTiles uses row-range arithmetic and iterates only candidate rows; current frame metrics average over visible tiles. ICW-342 remains a proposed measurement task, but the previous full-list scan description is stale. |
| F-09 swallowed callback exceptions | **Partially confirmed** | TileWorkItem dispatch still isolates claimant callback exceptions with empty catches. This protects other callbacks but removes direct diagnostic evidence. Consider counters/logging without allowing a callback to break cleanup. |
| F-10 dead CanvasLayerPlan/Revision items | **Not promoted** | The previous pass's evidence is insufficient for me to repeat those claims at this fixed point. |
| F-11 docs drift / ADR index | **Confirmed** | ADR-0008 exists in the tree but is absent from docs/ADR/README.md; ADR-0004 has conflicting status and stale implementation details. |
| F-12 mega-commit size | **Historical observation** | Not a current correctness finding; no recommendation in this report. |
| F-13 source-text tests | **Not re-counted** | ICW-022 remains In Progress and behavior-level integration coverage is still missing for the new live append flow. I do not repeat the previous exact count. |
| F-14 static Serilog | **Not re-audited** | Not promoted in this pass. |
| F-15 settings reset/migration | **Not re-audited** | Not promoted in this pass. |
| F-16 spatial/camera nits | **Mixed / tracked** | The LiveSpatialIndexService concurrent-publish early return remains in source and is already described by ICW-063; other nits were not promoted without re-verification. |

## 5. Existing work that should remain the owner

These existing records cover related areas and should be reconciled rather than bypassed with duplicate tickets:

| Existing record | Current recorded state | Audit guidance |
|---|---|---|
| ICW-129 FastNoise2 background noise | In Progress | Add the missing native build/provisioning step and CI evidence. Its scope already names the native DLL. |
| ICW-335 CI submodule checkout | Done | Keep its managed-source fix; do not treat it as proof that the native library is available. |
| ICW-005 DPI-aware resize/surface policy | To Do | Keep as the owner of DPI and surface policy work. |
| ICW-022 MainWindow decomposition | In Progress | Continue extracting scene/render orchestration; do not split the window just to satisfy a line-count metric. |
| ICW-034 coalescing render fault handling | Done | Extend its tests/contract for completion-boundary request preservation. |
| ICW-063 live spatial publish semantics | Proposed | The second PublishSnapshotAsync caller returns immediately when a publish is already in progress. Existing tests exercise Add during a single publish, not two overlapping publish callers. The ticket already describes this ownership gap. |
| ICW-305 cache eviction policy | Proposed | Resolve whether FIFO/dictionary-order eviction is acceptable before implementing LRU. |
| ICW-342 render orchestration scan measurement | Proposed | Keep the measurement requirement. Re-check the current visible-row lookup rather than carrying forward the old all-tiles scan claim. |
| ICW-P0-TRANSACTIONAL-REGEN | Proposed | Its rollback scope is RegenerateSceneAsync; live append needs explicit coverage as described in F-02. |
| ICW-327 claimant registration refresh | Done | The functional refresh fix is present, but the callback-disposal lock interaction in F-04 is not covered by its regression test. |

## 6. Recommended implementation order

1. **Restore CI first.** Add a pinned native FastNoise2 build/provision step under ICW-129. Verify the native DLL is copied to the correct app/test/benchmark outputs and run the entire workflow.
2. **Define and test live append commit semantics.** Stage complete catch-up batches or commit each row consistently. Add cancellation/failure injection tests before further live-mode feature work.
3. **Fix coordinator lifecycle and claimant locking.** Make Dispose atomic/idempotent, ensure pre-start cancellation cleans up admitted work, and move blocking registration disposal outside the callback's lock.
4. **Fix scheduler and interest snapshot publication.** Replace task-status-based worker ownership with an atomic exit/handoff protocol; publish immutable interest snapshots and reject invalid default state.
5. **Reconcile frame architecture documentation.** Decide copy-vs-zero-copy, update ADR-0004/index/CanvasFrame comments, retire or wire FrameBufferPool, and benchmark the active path.
6. **Close already-tracked gaps through their owners.** ICW-063 publish semantics, ICW-005 DPI policy, ICW-022 decomposition, ICW-305 eviction policy, and ICW-342 orchestration benchmarks should remain visible and receive evidence-backed dispositions.

Do not mark concurrency tasks Done from a passing unit suite alone. The regression tests should force the exact interleavings described above with barriers or controlled test seams, rather than rely on Thread.Sleep stress loops.

## 7. Assumptions and open questions

- The fixed point is the latest main commit observed before report publication. Branch protection was enabled; this audit did not alter source code.
- The missing native DLL is expected to be built or provisioned from a native FastNoise2 dependency, but the repository does not currently specify that mechanism in CI.
- The intended behavior when Live mode is paused during a multi-row catch-up has not been specified: discard uncommitted rows, or retain them and publish each row. Either policy can be correct if applied consistently.
- The target viewport-size distribution and expected frame rate are not provided, so the WriteableBitmap copy's performance cost cannot be quantified beyond the upper-bound byte-volume calculation.
- The coordinator's public thread-safety contract is not documented as UI-thread-only. Findings F-03 through F-06 assume concurrent calls are valid or at minimum must fail safely.

## 8. Source ledger

All repository source links below are pinned to the audited commit:

- [Latest CI run and log](https://github.com/TheMasonX/InfiniteCanvasWPF/actions/runs/47028933279)
- [CI workflow](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/.github/workflows/ci.yml)
- [Rendering project dependency](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj)
- [MainWindow live append and render path](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.App/MainWindow.xaml.cs)
- [TileWorkCoordinator](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs)
- [ViewportInterestSet](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Rendering/BackgroundTileContracts.cs)
- [CoalescingAsyncAction and tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Core/CoalescingAsyncAction.cs) · [tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs)
- [LiveSpatialIndexService and tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/src/InfiniteCanvas.Spatial/LiveSpatialIndexService.cs) · [tests](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/tests/InfiniteCanvas.Tests/LiveSpatialIndexServiceTests.cs)
- [ICW-129](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/docs/tasks/tickets/ICW-129-fastnoise2-background-noise.md) · [ICW-335](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/docs/tasks/tickets/ICW-335-ci-submodule-checkout.md) · [ICW-063](https://github.com/TheMasonX/InfiniteCanvasWPF/blob/af021eda3780d178955c9b8cc974c80c9c811bf0/docs/tasks/tickets/ICW-063-live-index-publish-hardening.md)
- [.NET CancellationTokenRegistration.Dispose contract](https://learn.microsoft.com/en-us/dotnet/api/system.threading.cancellationtokenregistration.dispose?view=net-10.0)

---

**Audit conclusion:** The current codebase has solid seams and meaningful hardening history, but the build is presently not reproducible in CI, the newest live append path lacks a consistent commit boundary, and several concurrency primitives still rely on narrow timing assumptions not covered by tests. Fix the build and add deterministic interleaving tests before considering the rendering pipeline stable.
