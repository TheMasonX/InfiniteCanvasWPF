# Per-viewport follow controls, 2026-12-04

ICW-387 now has pane-local Play and Pause controls, View N labels, positional follow persistence, and explicit pause semantics.
The Windows regression proves independent follow and idle behavior for two controls sharing a growing source.
Release build passes. Core tests pass 253 cases. Windows tests pass 68 cases.
ICW-388 uses 64-bit request sequences. Three focused tracker tests pass, including the signed 32-bit boundary.
Interactive desktop verification and persisted pane lifecycle checks remain open under ICW-387.
Next, finish those checks and implement transactional scene replacement under ICW-P0-TRANSACTIONAL-REGEN.

The render loop now isolates pane failures and logs the source identity. Healthy later panes still receive their render attempt.
Publication now checks the captured camera, viewport size, and source content identity against current state.
Deterministic blocked-worker and failing-provider host tests remain required before closing ICW-382 and ICW-385.

## Additional reliability work

Scene generation and index preparation now preserve the active scene until both succeed.
The running application probe verifies invalid second generation preserves tiles, index, bounds, and visible items.
Settings save errors no longer prevent shutdown cleanup from starting.
Full rollback after source installation and first publication remains open. Shutdown cancellation also needs deterministic coverage.
Release build passes with zero warnings. Core tests pass 254 cases and Windows tests pass 68 cases.
