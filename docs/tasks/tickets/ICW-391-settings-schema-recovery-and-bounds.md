---
id: ICW-391-settings-schema-recovery-and-bounds
key: ICW-391
title: Preserve rejected settings files and bound persisted viewport assignments
status: Done
type: Bug
priority: P2
tags:
  - settings
  - persistence
  - migration
  - input-validation
dependsOn: []
related:
  - ICW-043
  - ICW-029
  - ICW-386
  - ICW-387
links:
  - src/InfiniteCanvas.Core/CanvasUserSettings.cs
  - src/InfiniteCanvas.Core/CanvasDisplaySettings.cs
  - src/InfiniteCanvas.App/MainWindow.Views.cs
  - src/InfiniteCanvas.App/MainWindow.xaml.cs
  - tests/InfiniteCanvas.Tests/CanvasUserSettingsTests.cs
  - docs/audits/infinitecanvaswpf-external-audit-validation-audit-26-12-04-00-25-00.md
created: 2026-12-04
updated: 2026-12-04
---

# ICW-391 — Preserve rejected settings files and bound persisted viewport assignments

## Summary

CanvasUserSettingsStore.Load returns defaults for both first-run and rejected settings files. The app saves settings on close to the same path, so an unsupported future schema or invalid file can be silently replaced with defaults. A separate migration rewrites every loaded MinimumSparseTilePixelSize value of 96 to zero, even when 96 was deliberately saved by the current schema.

LoadViewConfiguration also clamps ViewCount but splits ViewportAssignments without an entry-count or string-length bound. RestoreMaps creates one control per parsed assignment, so a hand-edited or corrupted settings value can bypass the view-count clamp.

## Scope

- Distinguish missing settings, successfully loaded settings, migrated settings, unsupported schema, and invalid/corrupt settings.
- Preserve rejected original bytes and avoid overwriting an unsupported future schema with current defaults.
- Move the 96-to-zero migration to an explicit schema-version transition.
- Preserve a deliberate current-version MinimumSparseTilePixelSize of 96.
- Bound ViewportAssignments length and parsed entry count before constructing controls.
- Define how invalid assignments are normalized or rejected without allocating an unbounded number of panes.
- Keep settings save isolated from shutdown teardown (ICW-029 owns the cleanup guarantee).

## Acceptance Criteria

- A settings file with a version greater than CurrentVersion is not overwritten by closing the app.
- Malformed and invalid files are preserved or quarantined according to a documented recovery policy.
- A current-version setting with MinimumSparseTilePixelSize=96 round-trips unchanged.
- A legacy-version record with the old default value is migrated exactly once.
- ViewportAssignments parsing has named maximum character and entry limits, independent of ViewCount.
- Invalid/oversized assignment data cannot create more than the documented pane maximum.
- Tests prove original settings remain recoverable after load and save attempts.
- Core/Windows suites and app Release build pass.

## Evidence

At the audited source point, Load returns a new CanvasUserSettings for invalid/version-mismatched input and SaveSettings later writes to the same path. The 96 migration is a value comparison, not a version transition. LoadViewConfiguration clamps ViewCount to 1-4096 but does not bound the result of Split(',').

See R-03, R-04, and N-11 in the linked audit.

## Open Decision

Choose the rejected-file recovery behavior: preserve a backup and run defaults, open in read-only/recovery mode, or require an explicit user decision. Silent overwrite is not acceptable.

## Implementation evidence

Settings schema version 2 preserves a deliberate threshold of 96. Recovery preserves rejected files and opens with defaults. The demo and settings permit up to 16 map viewports.

Keep flat and nested version 1 coverage.


## Audit delta — 2026-12-04

Reopened because the nested version-1 schema bypasses the legacy minimum sparse-tile-size migration. Historical schema v1 saved the nested `{ Version, Display, DemoSimulation }` shape and contained `MinimumSparseTilePixelSize = 96`. Current `LoadForEditing` applies the 96-to-zero migration only in its flat version-1 branch; the nested branch deserializes and advances the schema version without migrating. The present regression fixture is flat-only.

Add a fixture matching the historical nested-v1 layout and assert that 96 migrates to the current default. Keep a separate current-version nested fixture with a deliberate 96 to prove the migration does not rewrite intentional current settings. Do not close until both layouts are covered.

## December 6 implementation

Migrate the old threshold for flat and nested version 1. Preserve a deliberate threshold of 96 in version 2.

See [batch review](../../handoffs/2026-12-06-viewport-audit-batch.md) for verification and remaining scope.
