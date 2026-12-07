# December 6 viewport audit batch

The format decision covers packed Gray8 and RGB24 tiles. Gray8 uses one unsigned byte per sample. RGB24 uses red, green, and blue bytes in sRGB order. Rows have no padding. Both formats are opaque. Tile keys identify the format and its storage cost. The RGB decoder, compositor, readout, and mapping remain separate tickets. The current decoder and compositor reject RGB data at their unsupported boundaries.

## Review by ticket

| Ticket | Review perspectives | Evidence |
| --- | --- | --- |
| ICW-396 | Existing sources retain Gray8 defaults. RGB24 has explicit channel order and distinct cache identity. | Boundary tests cover packed layout and reject unsupported formats. |
| ICW-404 | Allocation and reservation use the same format size. Large dimensions and impossible admission need explicit limits. | Format-aware budget and overflow tests exercise those limits. |
| ICW-076 | Same-key requests coalesce through publication. Host requests still receive the result and only one source operation runs. | A barrier holds the terminal handoff and exercises a second claimant. |
| ICW-340 | A rejected frame leaves the displayed grid intact. Callback and provider failures preserve the prior accepted frame and its tooltip. | Windows behavior tests force preparation failures. |
| ICW-384 | Labels and boxes are independent. Omitted layers are hidden. Existing retained elements update when the flags change. | Windows behavior tests exercise visibility combinations. |
| ICW-394 | Selection uses the displayed frame. Smaller containing boxes win overlap ties. Hidden labels and boxes do not create targets. | Windows tests exercise nested, hidden, and overview cases. |
| ICW-391 | Historical flat and nested settings migrate. Schema version 2 preserves a deliberate threshold of 96. | A nested fixture verifies migration and round trip. |
| ICW-386 | The coalescing test controls worker entry. Both claimants receive the first factory output. | The test uses a held scheduler and checks completed callbacks. |
| ICW-381 | Source replacement withdraws old pane interest. Shared pins and detail priority survive unrelated pane removal. | Registry tests cover multiple sources, mips, and a shared budget. |
| ICW-387 | Saved latches apply before initial pane rendering. Following uses current bounds after feed preparation. Paused panes retain their own latch. | A separate reviewer checked event ordering, and the model test proves the alignment calculation. |

The layer extension API, external adapter stress, and focused viewport fairness remain open.

## Runtime evidence

Computer Use checked three live maps in the Release demo. View 2 changed its own follow state. Labels remained visible after the box toggle turned off.
A separate WPF probe captured the first accepted frame from two following panes after regeneration. Both frames reached the new downweb end.
The Release solution builds with zero warnings and errors. All 276 Core tests and 75 Windows tests pass. Tracker validation covers 291 task files.
