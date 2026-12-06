# InfiniteCanvasWPF — External Audit Reconciliation and Round 6 Review

**Review date:** 2026-12-06  
**Code fixed point:** `ed4b41c1e4e23003b454c02546b4c2ef886a8613`  
**Audit identity:** `ede223f755c304e9c6e58c5f19be57f4f2d6c3445175faceba30de13e1cfa24d`  
**Method:** Current-source/task review plus inspection of the supplied audit ZIP and Round 6 report. Static only; no local .NET/UI tests run. No application code changed.

## Executive summary

The supplied reports are useful, but their claims need version reconciliation. I archived the original Round 1, Round 2 and Round 6 documents without rewriting their historical conclusions. The ZIP's Round 3 RGB/readout audit is represented by this reconciliation and by the reviewed ICW-395..405 task proposals; the original ZIP itself remains the source artifact.

Verified at the fixed point:
- The material pipeline is Gray8-specific: placeholder is a byte, payload/accounting assumes one byte per pixel, and the WPF encoded-image adapter converts non-Gray8 images to Gray8 before canonical resizing and uses decoder frame zero.
- RGB requires a coordinated payload/cache/compositor/readout/accounting change, not merely decoder support.
- Round-6 U-03 duplicates the prior pixel-phase finding.
- U-04 extends ICW-340's atomic frame/layer publication: tile-grid state is updated before accepted-frame publication.
- U-05 is a demo-host limitation: all panes receive the same `_materialReports`. This is correct for today's shared sample source, but insufficient for distinct pane sources.
- U-01 is confirmed selection tie-break behavior. U-02 is a policy conflict: current ICW-394 notes exact hit bounds for hidden boxes, while its intended rule says expanded targets should apply only when visible.
- U-06 is a confirmed invalidation mechanism but unmeasured performance impact.

## External audit disposition

| Audit | Fixed point | Disposition |
|---|---|---|
| Round 1 deep audit | `519759b` | Historical baseline; partial coverage; CI/concurrency claims superseded. |
| Round 2 audit | `6ffec78` | Historical delta; Round 3/current tracker corrects its stale claims that `CoalescingAsyncAction` and coordinator `Dispose` remain broken. |
| Round 3 RGB/readout audit | `ed4b41c` | Strategic readiness review. Gray8 claims verified; no format decisions implied. |
| Round 6 hit-testing/overlay audit | `6ffec78` | Focused static review; findings reconciled below. |

## Round 6 findings

| ID | Review and existing owner |
|---|---|
| U-01 | Confirmed: equal containing-box and center distances fall through to ordinal ID, not smallest area. Extend ICW-394 with concentric/overlap tests and decide priority. |
| U-02 | Hidden items remain eligible for exact-bound selection. ICW-394's implementation notes conflict with its visible-target policy; decide both-hidden behavior before changing code. |
| U-03 | Confirmed nearest/interpolated pixel-center phase mismatch. Merge into existing compositor sampling consistency work; no duplicate ticket. |
| U-04 | Confirmed grid updates before `PublishFrame`. Extend ICW-340 to stage/commit grid state with accepted frame and test reject/throw. Pixel snapping is a separate visual check. |
| U-05 | Confirmed all demo panes construct overlays from shared reports. Extend ICW-343/385 with source-bound overlay data and a two-source test; no generic plugin registry. |
| U-06 | Confirmed each report revision invalidates each edge overlay. Measure paused/distant panes before implementing row-range invalidation. |

## ICW-395..405 task review

The task proposals are useful, but are not resolved specifications:
- ICW-395 is an epic only; child tickets own implementation.
- ICW-396 is a decision gate. Choose only required formats and define layout/stride, channel order, precision/range, alpha, color profile, cache identity, placeholder and safe allocation limits. Do not infer Gray16/float.
- ICW-397 must keep mapping pane-local and non-destructive. RGB “colormap” could mean channel LUTs, scalar projection plus palette, or an RGB transfer transform; these are different.
- ICW-398 preserves Gray8 fast paths and requires benchmarks before multiplying specialized loops.
- ICW-399 separates raw samples, display mapping, overlays and formatting; `CanvasPixelSample` is a public compatibility boundary.
- ICW-400 remains eventual/P3; HSV is a readout conversion, not cache storage by default.
- ICW-401 defines source precision before mip reduction, decoder frame policy and ICC behavior.
- ICW-402 bounds and validates palette import and records licenses for bundled data.
- ICW-403 separates defect measurement from rendered overlay color.
- ICW-404 uses one format-derived byte-cost source, checked wide arithmetic and runtime array limits.
- ICW-405 replaces source-text tests only in touched areas with behavior tests and a format matrix.

**Unresolved:** exact bit depths, alpha/premultiplication, ICC policy, RGB mapping semantics, built-in vs host-provided palettes, calibration and units. Do not change FR-84 or ADR policy until those are decided.

## Architecture and sequence

Use existing seams: tile descriptor/materializer, accepted `CanvasFrame`, `ICanvasSceneSource`, and `ICanvasLayerProvider`. Add a source-bound overlay adapter only when distinct-source fixtures require it. Avoid a generic plugin/service-locator framework. Treat `MainWindow` as composition root; extract live append/pane lifecycle only behind behavior tests.

Priority: ICW-396 decision → ICW-076/340/386 correctness gates → ICW-398/404/405 → ICW-399/397/403 → ICW-401/402 → ICW-394 and ICW-343/385 source-specific policy → ICW-400 later.

**Limits:** fixed point above; static review; no performance or Windows UI test execution. External audit claims are not automatically verified merely because they were uploaded.