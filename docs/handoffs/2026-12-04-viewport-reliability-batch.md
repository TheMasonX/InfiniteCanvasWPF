# Viewport reliability batch

- ICW-392 limits each tile to three failed attempts with backoff. The full host still needs timed, multi-pane recovery evidence.
- ICW-391 migrates old settings and preserves rejected files. Layout restoration and the demo both cap map viewports at sixteen.
- ICW-389 rejects camera operations that produce a nonfinite world origin.
- ICW-393 preserves independent zoom floors at small scales.
- ICW-383 moves the nearest existing region corner with Ctrl+Shift-click. The wider region and toolbar contract remains open.

The Release solution build, Core and Windows suites, and tracker validation are the gates for this batch.
The Release build reports zero warnings and errors. All 261 Core tests and 71 Windows tests pass. Tracker validation covers 280 task files.
