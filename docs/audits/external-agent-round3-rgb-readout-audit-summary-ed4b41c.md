# External agent Round 3 — RGB, Colormap, and Readout Readiness (reviewed summary)

**Source fixed point:** `ed4b41c` (2026-12-04)  
**Source:** uploaded `InfiniteCanvasWPF-audits.zip`, entry `InfiniteCanvasWPF-audit-round3.md`  
**Note:** This repository document is a review summary, not a verbatim replacement for the source report. The original bundle remains the authoritative copy of the agent's full text.

## Main claim

The current implementation is Gray8-only across public readout, tile payload, descriptor placeholder, cache/accounting and compositor. The Windows encoded-image adapter converts non-Gray8 to Gray8 before resize and uses frame zero. The audit's conclusion that RGB needs a coordinated contract, compositor, cache and readout change is source-supported.

## Findings preserved from source

- P-01 public `CanvasPixelSample` is byte-specific; generalization is a public API compatibility change.
- P-02 tile payload/cache identity does not include a pixel-format descriptor.
- P-03 accounting assumes one byte per pixel across validation/reservation/eviction.
- P-04 compositor has repeated Gray expansion sites and specialized interpolation paths; retain a measured Gray8 fast path.
- P-05 pane-local display mapping must affect frame equality/publication state.
- P-06 defect overlay/readout is currently scalar Gray byte; RGB semantics need an explicit contract.
- P-07 formatting in `MainWindow` should not expand the composition root.
- P-08 readout probes resident mip, not necessarily native pixels; report the actual sampled mip.
- P-09 RGB payloads multiply resident memory and need checked format-aware budgets and array limits.
- P-10 encoded adapter converts to Gray8 before scaling; preserve source format before reduction if RGB/precision is required.
- P-11 mip reduction is Gray8-specific.
- P-12 arbitrary palette import needs bounded validation, settings policy and license provenance.
- P-13 the FR-61/FR-84 and ICW-337/343 boundaries need deliberate reconciliation.
- P-14 format tests must be behavioral, not source-text wiring checks.
- P-15 new compositor work requires recorded performance baselines.

## Review correction

The report records the high-level RGB/colormap/readout direction as a human request, but that does **not** settle Gray16/float, channel order, alpha, ICC, RGB palette semantics, calibration or built-in-vs-host palette ownership. ICW-396 is retained as a proposed decision gate. HSV remains eventual/P3.

## Proposed task decomposition

ICW-395 epic; ICW-396 format decision; ICW-397 pane-local display mapping; ICW-398 compositor; ICW-399 readout contract; ICW-400 eventual HSV; ICW-401 encoded adapter; ICW-402 palette definitions/import; ICW-403 overlay semantics; ICW-404 byte accounting/allocation; ICW-405 format matrix and test-quality improvements.

Static audit only; the source agent did not run build/tests or the repository task validator.