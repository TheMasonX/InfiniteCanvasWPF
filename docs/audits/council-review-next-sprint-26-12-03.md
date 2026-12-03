# Council Review, Next Sprint Scope

## Decision

Run a one-week, evidence-first sprint for CI, noise continuity, one compositor proof, and current manual acceptance checks.
Defer coordinator fixes until deterministic tests reproduce each finding.

## Evidence Reviewed

- [Design document](../../DesignDoc.md)
- [Requirements registry](../requirements/functional-requirements-and-invariants.md)
- [Active task list](../tasks/active-tasks.md)
- [Task tracker](../tasks/task-tracker.md)
- [ICW-069 sprint task](../tasks/tickets/ICW-069-phased-sprint-plan.md)
- [ICW-076 materializer task](../tasks/tickets/ICW-076-background-tile-mip-levels.md)
- [ICW-129 noise task](../tasks/tickets/ICW-129-fastnoise2-background-noise.md)
- [ICW-337 readiness task](../tasks/tickets/ICW-337-external-material-inspection-readiness.md)
- [ICW-341 host evidence task](../tasks/tickets/ICW-341-external-host-parity-and-runtime-stress.md)
- [ICW-343 adapter task](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md)
- [ICW-364 visual comparison task](../tasks/tickets/ICW-364-moire-pattern-visual-regression.md)
- [ICW-365 live report task](../tasks/tickets/ICW-365-live-slit-report-updates.md)
- [ICW-369 through ICW-376 coordinator findings](../tasks/active-tasks.md)
- [Viewport readiness audit synthesis](./audit-synthesis-production-readiness-26-12-02-23-37-25.md)
- [External production-readiness audit](./external-production-readiness-and-reusable-viewport-integration-audit-26-12-02-23-19-00.md)
- [Production readiness council report](./council-review-production-readiness-26-12-02-23-37-25.md)
- [Previous viewport handoff](../handoffs/2026-08-23-rendering-performance-and-first-consumer-mvp.md)
- [Next sprint handoff](../handoffs/2026-12-03-next-sprint-proof-first.md)

The review uses commit `d49c89ecda458b207f1da320dc5928f515e31ae6`.
The direct HEAD check confirms this hash.

## Findings

| Seat | Recommendation | Confidence | Blocking concern |
|---|---|---:|---|
| Viewport sequencing | Add a narrow ICW-341 materializer-to-compositor test. Do not expand contracts before consumer approval. | 90% | The first consumer and matrix approver remain unknown. |
| Coordinator sequencing | Serialize ICW-369 then ICW-370. Run ICW-372 in a separate lane. Keep shared coordinator edits under one owner. | 95% | Six tickets share coordinator files, and their tests have not run. |
| Sprint synthesis | Prioritize CI, ICW-129 seam evidence, ICW-341 compositor proof, and ICW-365 and ICW-379 manual checks. Defer coordinator implementation until deterministic reproduction. | 91% | Manual checks need a Windows owner, and remote CI needs the whitespace correction. |

## Synthesis

The latest CI run passes native provisioning and all build, test, and benchmark steps.
The quality gate fails only on trailing spaces in four audit lines.
The local worktree removes those spaces.
Require the next remote run to pass before CI is green.

The focused `BackgroundTileMaterializerTests` suite passes 14/14.
The task record now lists the same-key reset, both completion orders, and canceled-success evidence.
ICW-343 now matches the In Progress status in both live trackers.
The task validator passes 264 task files and skips 5 legacy markdown files.
`git diff --check` passes with an existing line-ending notice for the ICW-365 ticket.

The sprint contains three lanes.
The first lane closes CI and ICW-129 seam evidence.
The second lane adds the narrow ICW-341 compositor test.
The third lane validates ICW-365 and ICW-379 manually.

This plan does not authorize source implementation changes.
The worktree contains user edits, so do not stage, commit, or push without owner approval.

## Dissent

The coordinator seat recommends ICW-369 and ICW-370 implementation, with ICW-372 in a separate lane.
The sprint synthesis seat recommends deterministic reproduction before any ICW-369 through ICW-376 implementation.
This review chooses reproduction and evidence first.
The implementation sequence remains useful after a reproduction gate passes.

The viewport seat supports the compositor proof even without consumer approval.
The consumer approval gate applies to contract expansion and adoption claims, not this test.

The viewport seat reported a baseline mismatch.
The direct HEAD check confirms the review baseline listed above.

## Acceptance Criteria

- A new remote CI run passes all quality and build jobs.
- ICW-129 proves horizontal and vertical continuity at mip zero and one reduced mip, then records a fresh-application result.
- ICW-341 proves source-neutral materializer bytes affect production compositor output pixels.
- ICW-365 confirms new live reports appear and earlier report positions stay fixed.
- ICW-379 confirms pause, idle resume, and settings persistence after restart.
- The task validator and whitespace check pass.
- No readiness, parity, or performance claim exceeds the available evidence.

## Open Questions

- Who approves the first consumer matrix?
- Who performs the Windows manual checks?
- Who authorizes a selective commit for the CI whitespace correction and the remaining task records?

## Review Artifacts

Three independent reviews recorded prompts, notes, evidence, and handoffs under `D:\Temp\Subagents\sprint-orchestration-2026-12-03\`.
