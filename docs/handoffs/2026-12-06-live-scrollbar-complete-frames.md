# Live scrollbar complete-frame handoff

## Status

ICW-412 remains in progress. Commit `bdab24c` contains the earlier full-frame navigation baseline. The current follow-up coalesces scrollbar targets and stops queued right-anchor movement after release.

## Evidence

The Release app passed its build with zero warnings and errors. The full suite passed 277 Core tests and 85 Windows tests. The task tracker validated 298 files.

The 30-second 4 × 4096 scrollbar profile processed 955 thumb updates. It published 182 complete frames during movement and one final frame 117 ms after release. Dispatcher heartbeat p95 was 50.3 ms. The run allocated 3.56 GB and reached 1.62 GB working set.

The anchor-pan profile published one frame after release, 34.6 ms later. Direct scrollbar scrubs moved to new world positions. Both sampled screens showed complete material texture.

## Next step

Profile allocation and working-set growth during long scrollbar scrubs. Capture ETW presentation data when the environment permits. Keep full-frame publication as a hard requirement.
