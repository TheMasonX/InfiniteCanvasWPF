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
