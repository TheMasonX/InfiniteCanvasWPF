# InfiniteCanvasWPF — Delta Report: `AnnotationLabelSelector`'s Tie-Break Direction Is Inconsistent Between Selection and Display

**Previous reports:** twenty-nine prior audits, all in `docs/audits/`.
**This report's commit:** `main` tip — full recursive diff against the last session's tree confirms **zero changes since the last report**. This round follows up on `ICW-347` (annotation overlay scalability, In Progress, P0), specifically the bounded-label-selection algorithm it introduced.

---

## 1. Finding: the algorithm that decides *which* labels survive a tie ties in the opposite direction from the algorithm that decides *display order* among ties

`AnnotationLabelSelector.SelectTopPriority` implements a standard bounded top-K selection: a min-heap (`PriorityQueue`, ordered "worst first" so the worst item is always the cheap one to evict) keeps the `maxLabels` highest-priority items as it scans `visibleItems`, then sorts the survivors "best first" for final display. `ICW-347`'s own scope explicitly requires: *"Rank the bounded labels by descending `SampleAnnotation.Metrics.Severity`, with a deterministic annotation-ID tie-break."*

I traced both comparers precisely:
- **`WorstFirstComparer`** (governs which items survive the cut): for two items tied on numeric priority, it computes `StringComparer.Ordinal.Compare(right.AnnotationId, left.AnnotationId)` — working through the sign convention against how the queue actually uses it (`Compare(...) > 0` on line 57 triggers an eviction-and-replace), this means **among tied candidates, the alphabetically *later* ID is treated as better and survives; the alphabetically *earlier* ID is treated as worse and gets evicted first** when a boundary tie has to be broken.
- **`CompareBestFirst`** (governs display order among the survivors): for the same kind of tie, it computes `StringComparer.Ordinal.Compare(left.Id, right.Id)` — a plain ascending compare used directly in `.Sort`, meaning **the alphabetically *earlier* ID sorts first (displays as more important)**.

**These are opposite conventions for the same underlying field.** A maintainer reading either comparer in isolation would reasonably assume "the annotation-ID tie-break" means one consistent rule applied throughout this class — instead, the rule that decides who gets a label slot at all favors higher IDs, while the rule that decides who's shown first among the winners favors lower IDs. There's no comment anywhere in the file explaining why these would need to differ, which is the main reason I'm treating this as a likely oversight rather than an intentional design choice worth leaving alone — `ICW-347`'s own scope text just says "deterministic," not "different rules for selection versus display," and two independently-chosen-but-opposite directions for the identical comparison is the kind of thing that's much more often an accident of writing the two comparers at different times than a considered decision.

**Why this is worth fixing rather than shrugging off as harmless:** it doesn't cause incorrect output in the sense of picking the "wrong" annotations by severity — genuine severity differences are unaffected, this only bites at exact numeric ties. But it does mean the resulting behavior is harder to reason about and explain than a single sentence should require ("ties go to the lower ID, everywhere, for both selection and display" would be one clean rule; the current code needs two sentences with opposite directions to describe correctly). Given `ICW-347` is P0 and still In Progress, this is a good time to pick one direction and make both comparers agree, before more logic gets built on top of either one's current behavior.

**Recommendation:** pick one tie-break direction (either works; lower-ID-wins is the more common convention and matches `CompareBestFirst`'s existing direction) and make `WorstFirstComparer`'s tie-break agree with it — i.e., change `WorstFirstComparer`'s tie clause to also effectively favor the lower ID surviving, by flipping which side of the comparison the eviction target lands on. Add a unit test with two same-severity annotations straddling the `maxLabels` boundary, asserting the surviving one and the display order agree on which ID is "preferred."

**Confidence:** 90% (both comparers' exact sign behavior traced through their actual call sites in `SelectTopPriority`, not just read in isolation — I verified line 57's eviction condition and line 72's sort usage to confirm the practical effect of each comparer's tie-break, rather than assuming from the code's surface shape). The remaining uncertainty is whether the team considers this worth fixing at all, since it's a real inconsistency but a narrow-impact one (exact-tie boundary cases only).

---

## 2. Corrections Summary Table

| Item | Status | Finding | Basis |
|---|---|---|---|
| `AnnotationLabelSelector`'s tie-break | Part of `ICW-347`, In Progress | **New finding**: `WorstFirstComparer` (selection) and `CompareBestFirst` (display) break ties on `AnnotationId` in opposite directions, with no comment explaining why. Recommend unifying to one direction plus a boundary-tie regression test, folded into `ICW-347`'s existing scope rather than a new ticket. | §1 |

---

## 3. Assumptions & Open Questions

- I did not check whether `ICW-347`'s existing test suite (`AnnotationOverlayPoolingWiringTests.cs`, referenced in its ticket file but not read this session) already exercises a tied-priority boundary case — if it does and asserts a specific direction, that would settle which comparer is "wrong" relative to the other rather than leaving it as a symmetric choice.
- The rest of `ICW-347`'s substantial scope (WPF-vs-raster gating, the 100k/1M-annotation benchmark, eager full-scene generation before publish) was not re-verified this session — this report is narrowly scoped to the one algorithm read in full.
- Still outstanding from prior sessions: a full side-by-side comparison of `SampleImageTile`'s legacy generation path against `BackgroundTileMaterializer` to independently size the `ICW-338`–`341` cleanup, and `icw-wave-e-audit-delta-7`/the two external-audit-review documents, both flagged multiple sessions ago and still unread.

---

*Methodology note: this session read `AnnotationLabelSelector.cs` in full as a follow-up to last session's flagged `ICW-347` candidate, and specifically traced both comparers' sign conventions through their actual call sites (the eviction condition and the final sort) rather than trusting their surface resemblance to conclude they were consistent — which is what surfaced the direction mismatch.*
