# Multi-viewport render latency review

## Question

Does a pan in the primary map wait for another map to prepare a newly selected feed?

## Source review

The previous dispatcher pass awaited each pane in order. Feed preparation and its first index publication occupied that pass before a later pan could start another pass. Tile completion also requested the entire pass, even though it changed one pane's resident content revision.

Each pane now owns a coalesced render queue and a scratch buffer. Two raster workers can run at once. Feed metadata preparation remains outside that limit. Pan and tile completion request their own pane. A source can share one preparation operation across panes. The render captures the annotation index and raster options before the worker starts.

The overlay review found that a tile refresh could repeat label ranking before it checked retained visuals. The presenter now reuses ranking when the provider revision and ordered item references match. A test verifies that a provider revision change recalculates ranking.

## WPF probe

The Release probe ran without a debugger. It used a three-map demo with about 16,384 tiles. The probe warmed the primary map, disabled live ingestion during the measured trials, and changed the second map to an unprepared feed. It immediately requested a primary camera move and measured elapsed time to the matching accepted frame. Numbers are milliseconds.

| Run | Foreground samples | Foreground median | Second feed samples |
| --- | --- | ---: | --- |
| Serial baseline | 1341.1, 1037.3, 1477.9, 1337.1 | 1339.1 | 3242.2, 1932.6, 1453.9, 1304.1 |
| Independent queues and pane tile refresh | 48.3, 26.8, 28.4, 49.8 | 38.4 | 4035.9, 1920.2, 2158.4, 1096.7 |

The probe measures input-to-publication latency in the app. It does not measure compositor presentation or claim a 60 Hz frame rate. The first post-change probe accepted one matching frame before timing out on a later trial. The complete rerun explicitly disabled the live timer after initial startup and included pane-specific tile refresh. Feed preparation still uses CPU and memory on the same machine.

Relevant backlog items are ICW-385, ICW-382, and ICW-347. Sustained simultaneous pan and active live ingestion still need a matched presentation trace.

## December 6 dev branch follow-up

The second review checked the dispatcher separately from the raster workers. The renderer now prepares wide viewport tile projections and request keys on a worker. A narrow view avoids the extra scheduling cost. Long tile-admission loops yield after every 64 requests. The dispatcher still commits pane interest, cache pins, and WPF visuals.

Cold-feed generation builds the initial spatial index on a worker and sorts only pending defects. A separate limit permits one cold build at a time. An index snapshot refresh during acquisition leaves the acquisition gate and the pane render queues free. Current queries continue to include arrivals during that refresh.

Hidden and disconnected panes withdraw cache interest and invalidate in-flight frames. A WPF probe verified these conditions. It moved the same control into a separate window and observed new frames from both maps. The probe exercises an independent WPF window on the same dispatcher. A docking library or cross-dispatcher host requires separate integration coverage.

A live append previously made an in-flight frame stale even when the pane showed older material. A paused pane now accepts that frame when its camera and the relevant revisions still match. This applies only when the append is beyond the captured viewport. A probe held both raster slots, committed one live row, and verified publication with the original render sequence and latest scene revision.

The live comparison enabled acquisition during the trials. Four trials changed a secondary map to an unprepared feed and moved the primary camera. A 10 ms input-priority timer recorded dispatcher intervals. The timer measures when the dispatcher services work. It does not measure display presentation.

| Dev build | Foreground pan samples, ms | Median, ms | Worst dispatcher heartbeat, ms |
| --- | --- | ---: | ---: |
| Before the append freshness fix | 49.2, 251.8, 352.9, 116.1 | 184.0 | 106.9 |
| After the append freshness fix and cold-feed sort change | 48.0, 59.3, 156.7, 33.2 | 53.7 | 77.6 |

The final run includes cold-feed preparation times from 1.0 to 5.0 seconds. The foreground frames can publish while the other feed prepares. The residual latency calls for presentation and allocation traces under sustained live pan. The Release build had zero warnings and errors. All 276 Core and 76 Windows tests passed.

## Windows performance counters and raster handoff

The Release probe ran on an Intel Core i5-6600K with four logical processors. Each live run used three maps and about 16,384 tiles. It panned a warm map while rotating a second map through four unprepared feeds. Live acquisition remained active. Windows Performance Monitor counters sampled CPU, ready threads, and private working set once per second for twelve seconds.

| Measurement | Previous copy | Direct draw |
| --- | ---: | ---: |
| Median foreground pan publication | 63.2 ms | 63.9 ms |
| Worst dispatcher heartbeat gap | 125.8 ms | 236.3 ms |
| Mean system CPU | 80.4% | 94.3% |
| Mean probe CPU in logical processors | 1.35 | 1.11 |
| Mean system ready queue | 15.5 | 35.3 |
| Peak probe private working set | 1.81 GB | 1.83 GB |

System load differed between runs. The live measurements leave the effect on dispatcher stalls and responsiveness unresolved. They do show runnable work already waiting for CPU time. This change keeps two raster workers.

A separate PerfMon pass reported 80 MB peak dedicated GPU memory for the probe on the GeForce GTX 1080. The capture had no per-process GPU engine samples. It establishes GPU memory allocation only. Mean system CPU was 61.6%, and the largest dispatcher gap was 403.4 ms.

The separate raster probe alternated the old and new paths for 72 measured draws per path and size. Both paths used the same resident material tile, defect, camera, and renderer. Each path retained its last three frames.

| Frame size | Previous median / p95 | Direct median / p95 |
| --- | ---: | ---: |
| 640 × 900 | 6.52 / 14.88 ms | 5.24 / 10.71 ms |
| 1280 × 720 | 11.31 / 21.45 ms | 9.12 / 15.93 ms |
| 1920 × 1080 | 23.23 / 38.46 ms | 19.17 / 31.53 ms |

The shared draw routine still renders the same material and defects. The raster worker draws them into the bitmap it publishes. A regression compares output pixels and reads the first frame from another thread after factory reuse and disposal.

Local logs are under `obj/perfmon-*`. The probes measure frame publication and raster time. A presentation trace during sustained live pan remains open.

## Repeatable live trace

The [live benchmark](../../benchmarks/InfiniteCanvas.LiveProbe/README.md) uses an isolated settings file and a fixed generation seed. The initial Release fixture used 2,048 tiles per source, three map controls, and four cold source switches on the same four-core machine.

The untraced run allocated 23.0 to 24.3 MB of managed memory per trial. Process CPU time ranged from 219 to 328 ms. End-of-trial working set ranged from 256 to 327 MB. The worst dispatcher heartbeat gap was 372 ms.

The attached EventPipe run used `dotnet-trace` managed thread sampling and the verbose GC profile. Blocked threads dominate the stack totals. `DrawResidentTile` had the largest exclusive share among application methods in that capture. Other sampled work included defect drawing and mip generation. These are wall-clock stacks, which include waiting.

The missing-payload raster path now fills each clipped row with a packed gray pixel. The change avoids per-pixel source checks in the placeholder path. A separate microbenchmark is needed to quantify its isolated effect. The capture does not establish a change in end-to-end stutter.

The runner completed all four trials with the profiler attached after the change. It produced trial CSV, stack summary, Speedscope, and raw EventPipe files under `obj/live-profile/verified`. That run recorded 22.9 to 25.6 MB of managed allocations and 188 to 391 ms of process CPU time per trial.

## Windows capture and aligned mip SIMD

The runner supports WPR CPU, GPU, and desktop composition capture. Windows returned `0xc5585011` before starting the trace in the current session. No ETL was produced.

The aligned Gray8 mip path expands eight pixels at a time with AVX2. It uses SSE2 for four-pixel groups and scalar writes for remaining pixels. The renderer checks CPU support at runtime. Interpolation and tile-edge sampling use their existing paths.

A Release probe rendered a 1921 × 1080 aligned mip on the i5-6600K. Each process warmed up with 15 frames and measured 70. Two process runs per mode gave median ranges of 7.59–8.55 ms with AVX2, 8.56–10.57 ms with SSE2, and 8.32–10.19 ms with scalar writes. These numbers include bitmap allocation and freezing. They do not establish a scrolling latency gain. Local samples are in `obj/simd-probe-results.txt`.

All 80 Windows tests passed. The aligned mip pixel test also passed with AVX2 disabled and with all hardware intrinsics disabled.

## Aligned row blending and Gray8 box reduction

The renderer now blends four aligned grayscale pixels at a time with AVX2. It uses the same double-precision calculation and rounding as the scalar path. The standalone Gray8 box reducer uses AVX2 for 16 complete output pixels per iteration. Scalar code handles partial vectors and odd edges. The current demo does not call the box reducer.

The checked-in SIMD probe ran in Release on the four-core i5-6600K. Each process ran 15 warmup and 60 measured iterations per operation. Four fresh processes ran with AVX2 off, on, on, and off. The build used a separate output directory because a running demo held the normal output files open.

| Operation | Scalar medians | AVX2 medians | Scalar p95 | AVX2 p95 |
| --- | ---: | ---: | ---: | ---: |
| Aligned row blend, 1921 × 1080 frame | 12.47–14.97 ms | 8.17–8.23 ms | 23.06–38.48 ms | 14.35–15.70 ms |
| Gray8 box reduction, 3843 × 2161 source | 16.72–17.07 ms | 1.42–1.64 ms | 20.28–21.73 ms | 2.34–3.55 ms |

The frame measurements include bitmap allocation, drawing, and freezing. The box reduction includes output allocation. These timings do not measure presentation. Raw results are in `obj/simd-round2/tracked-results.txt`. All 358 Release tests passed. The three focused parity tests also passed with AVX2 disabled.
