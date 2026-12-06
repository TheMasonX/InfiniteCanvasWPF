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
