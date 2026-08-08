# Fast Scroll Profiling Evidence, 2026-08-08

## 1. Reproduction and experiment metadata

User reports rapid scrolling while zoomed in. At `0.245x`, placeholder replacement is visible near the bottom. At `0.295x`, placeholders cover about half the viewport. At `0.353x`, placeholders cover about three quarters of the viewport. One run stopped generating further tiles.

The supplied artifacts are:

| Artifact | Path | Size | Saved at | SHA-256 |
| --- | --- | ---: | --- | --- |
| CPU profile | `artifacts/diagsessions/ScrollingReport20260808-1419.diagsession` | 32,874,165 bytes | 2026-08-08 14:21:26 local time | `FB5D0F1C5DC48909C5619316F4D48AE32DC74C80F1A6A93050A17B9D6415C970` |
| Memory profile | `artifacts/diagsessions/ScrollingReport_Mem20260808-1433.diagsession` | 129,695,278 bytes | 2026-08-08 14:33:46 local time | `20B18E6D73A3C16A94503AF92086C1C947F65D48B8B3ECD4F019506586F304A5` |

The memory profile ran much slower and covered less navigation than the CPU profile. These captures are not a matched A/B experiment.

The raw application log remains at `%LOCALAPPDATA%/InfiniteCanvas/logs/infinitecanvas-20260808.log`. The log contains multiple runs, so its records provide same-day context rather than exact profile correlation.

Repository metadata at investigation time:

- Revision: `4a99aeaa705b94c062499b66ad3cabd3c4210f38`
- .NET SDK: `10.0.302`
- Runtime: `.NET 10.0.10`
- Windows: `10.0.19045`
- Working tree: dirty with unrelated source and documentation changes
- Build configuration, debugger state, display refresh rate, and cache warm state: not recorded in the supplied profile summary

## 2. Observed log and profile values

### CPU profile, observed fact

- `BackgroundTileMaterializer.Request` generated work accounts for `35.28%` total CPU and `6.11%` self CPU.
- FastNoise native generation accounts for `11.77%` CPU.
- The managed FastNoise wrapper accounts for `7.52%` self CPU.
- WPF `presentationframework.dll` accounts for `22.5%` total CPU and `9.39%` self CPU.
- `UIElementCollection.RemoveInternal` accounts for `5.3%` CPU.
- `UpdateAnnotationLayer` accounts for `9.54%` total CPU.

### Memory profile, observed fact

- `System.Byte[]` accounts for `2,689` allocations and `352.47 MB`.
- Background materialization accounts for `117.46 MB` across `896` byte-array allocations in the supplied allocation view.
- `System.String` accounts for `640,162` allocations and `38.35 MB`.
- `System.Func<>` accounts for `543,020` allocations and `34.75 MB`.
- The CPU capture reports about `3.4 GB` maximum GC heap, `3.0 GB` maximum LOH, `3.8 GB` maximum working set, `156 MB/s` allocation rate, `64%` maximum time in GC, and four Gen 2 collections.

### Runtime log, observed fact

The same-day log shows increasing frame time as materialization volume grows:

- At `14:19:20`, `FrameDiag` reports `20.0 ms`, `300` resident variants, and `39,321,600` used bytes.
- At `14:19:55`, `FrameDiag` reports `30.6 ms`, `9,753` resident variants, `1,734,868,992` used bytes, and `48` in-flight variants.
- At `14:05:31`, another run reaches the `4,294,967,296` byte budget with `4,968` resident variants, `398` in-flight variants, and `149` evictions.
- At `14:05:56`, the same run reports `261` resident variants, `534` in-flight variants, and `5,306` evictions while the cache remains at `4,293,132,288` used bytes.
- At `14:06:07`, it reports `242` resident variants, `538` in-flight variants, and `5,414` evictions.
- Those high-pressure records report zero admission rejections, zero failures, and coordinator activity of about two to four active items with zero to two queued items.
- A whole-day search finds `72,881` completion records and `2,646` cancellation-request records. These counts combine multiple runs and do not identify one profile session.

The log therefore shows cache churn and continued completion activity. It does not show a coordinator deadlock or a direct admission-rejection event during the extracted high-pressure records.

## 3. Most likely controlling code path

### Confirmed defect, source-backed

`BackgroundTileMaterializer.Request` reserves byte capacity and stores the request in `_inFlightEpochs` before it submits work to `TileWorkCoordinator`.

The queued branch of `TileWorkCoordinator.CancelWorkItem` removed the queued item and disposed the coordinator lease. Before this change, it dispatched only the claimant failure callback. It did not dispatch the work-level failure callback that calls `BackgroundTileMaterializer.RecordWorkFailure` and releases the materializer reservation.

This created a reservation mismatch. The coordinator could report a small active and queued set while the materializer retained hundreds of in-flight reservations. Continued navigation could fill the byte budget with stranded reservations, force repeated eviction of resident variants, and leave visible tiles on placeholders. The mismatch matches the high-pressure log values and explains the report that generation stopped.

The fix dispatches both callbacks after the coordinator releases its lock. The post-lock dispatch prevents a coordinator-lock to materializer-lock inversion because materializer requests acquire those locks in the opposite order.

### Confirmed cost, not yet the complete cause

FastNoise generation is the largest CPU cost in the supplied CPU profile. A full `8192 x 4096` noise-only tile takes about `456.7 ms` in the existing benchmark artifact, and a full tile takes about `570.3 ms`. The corresponding mip-1 means are about `125.6 ms` and `147.9 ms`.

The current render path requests visible tiles at the selected mip and generates four coordinator workers at a time. At the reported navigation speed, that throughput cannot replace every newly exposed tile before it leaves the viewport. This explains ordinary placeholder pop-in, but it does not explain permanent loss by itself.

### Measured optimization candidate

`BackgroundTileMaterializer.Request` copies `sourcePayload.OwnedPixels` with `ToArray()` before the coordinator stores the result. The copy preserves source ownership because `BackgroundTilePayload` exposes a read-only view and the materializer must own resident bytes. Removing this copy requires an explicit ownership-transfer contract and parity tests. Do not remove it without that contract.

The annotation allocation profile also confirms a separate cost. `AnnotationGenerator.GenerateAnnotations` creates a feature-dictionary closure for each annotation. This work is not the controlling cause of tile starvation, although annotation visual-tree churn remains a CPU cost during frame publication.

## 4. Discriminating check and next capture

The focused regression test `BackgroundTileMaterializerTests.QueuedCancellation_ReleasesMaterializerReservation` now reproduces the queued cancellation path and passes after the fix. It verifies that a canceled queued request leaves no in-flight materializer reservation and preserves the completed tile's resident byte count.

Run one post-fix Release capture with the debugger detached. Use the same scene dimensions, window size, display scale, refresh rate, cache setting, and launch arguments as the supplied CPU run. Warm up for 10 seconds. Then repeat this action for 20 seconds: pan vertically at the fastest repeatable speed, first at `0.245x`, then at `0.295x`, then at `0.353x`. Stop after the third interval.

Collect the matching application log and CPU `.diagsession`. Record the revision, build configuration, debugger state, cache state, display refresh rate, and interval boundaries. During review, require all of these checks:

- `InFlightCount` returns toward zero after scrolling stops.
- `InFlightCount` does not grow while coordinator active and queued counts remain low.
- `AdmissionRejectionCount`, `StaleCompletionCount`, and `CancellationCount` remain interpretable at each interval.
- Resident payload bytes equal the sum of cached payload costs after work settles.
- Visible placeholder coverage decreases after the camera stops.

Run a separate memory profile only after the CPU capture. Use one zoom interval and a shorter fixed duration because the memory profiler changes throughput. Treat that result as an allocation profile, not as a timing comparison.

## 5. Limitations

- The CPU and memory profiles use different collection modes and different usable navigation durations.
- The supplied summary does not include exact profiler duration, build configuration, debugger state, display refresh rate, cache state, or launch arguments.
- The application log contains multiple runs and does not include a unique run identifier in each `FrameDiag` record.
- The existing `FrameDiag` records show cumulative counters. They do not prove that the profile window caused every recorded completion or eviction.
- The existing BenchmarkDotNet reports measure generation and overlay slices. They do not measure the full WPF navigation path or the materializer reservation leak.
- The black or flashing presentation path remains unproven by these captures. The prior composition-fence fix addresses a separate compositor handoff race.

## 6. Files and validation

Raw profile artifacts remain unchanged in `artifacts/diagsessions/`.

The code change is in `src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs`. The regression test is in `tests/InfiniteCanvas.Tests/BackgroundTileMaterializerTests.cs`.

Focused validation passed:

```powershell
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~BackgroundTileMaterializerTests.QueuedCancellation_ReleasesMaterializerReservation"
```

Post-fix validation also passed:

- Core tests: `218/218`
- Windows tests: `38/38`
- App Release build: passed
- Task tracker validation: `236` task files validated, `5` legacy markdown files skipped
- `git diff --check`: passed

The matched post-fix runtime capture remains pending.