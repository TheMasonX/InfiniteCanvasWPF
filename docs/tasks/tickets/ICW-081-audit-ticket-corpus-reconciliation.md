id: ICW-081
author: Copilot
key: ICW-081
title: Reconcile, archive, and validate the audit ticket corpus
status: In Progress
type: Epic
priority: P1
tags:
  - icw
  - task-tracker
  - documentation
  - archiving
  - provenance
  - validation
dependsOn: []
related:
  - ICW-036
  - ICW-084
  - ICW-147
links:
  - docs/tasks/README.md
  - docs/tasks/TASK_SCHEMA.md
  - docs/tasks/active-tasks.md
  - docs/tasks/task-tracker.md
  - docs/requirements/functional-requirements-and-invariants.md
  - scripts/Validate-TaskTracker.ps1
  - docs/audits/audit-synthesis-deep-dive-26-12-02-22-10-05.md
  - docs/audits/council-review-deep-dive-26-12-02-22-10-05.md
  - docs/audits/audit-synthesis-viewport-mvp-26-12-02-22-37-30.md
  - docs/audits/council-review-viewport-mvp-26-12-02-22-37-30.md
  - docs/audits/audit-synthesis-production-readiness-26-12-02-23-37-25.md
  - docs/audits/council-review-production-readiness-26-12-02-23-37-25.md
created: 2026-07-25
updated: 2026-12-02
---

## Summary

The audit corpus is not a reliable de-duplication or archive index. Reconcile ticket identities, tracker status, orphaned records, audit provenance, and active search paths before adding more audit-derived work.

This epic is the canonical owner for documentation consistency and archiving. Do not create a parallel task for the same corpus boundary.

## Audit Synthesis Additions (2026-08-04)

Audit synthesis finding F-021 added these concrete corpus actions:

- Fix the literal duplicate `status:` key in ICW-307 (deleted `status: Proposed`; `status: Done` retained) and the duplicated validation block in ICW-306/ICW-307.
- Correct the ICW-305 summary: `TileCacheBudget.TryReserve` prefers generated, unpinned entries and uses dictionary order only as a tiebreaker.
- Merge the publish-hardening ticket family ICW-008 and ICW-062 into ICW-063 (canonical). ICW-008 also carries the Done pixelometer ticket, so the publish-hardening file under ICW-008 must not remain ambiguous.
- Extend `Validate-TaskTracker.ps1`: reject duplicate YAML keys per frontmatter block, cross-check ticket status against active-tasks.md, and enforce key uniqueness. Coordinate with ICW-084.

## Scope

- Inventory every file under `docs/tasks/tickets`.
- Normalize identity, status, and required frontmatter without discarding useful findings.
- Merge or supersede duplicate concerns, including duplicate numeric identities such as ICW-065.
- Register, close, or explicitly archive orphaned ICW ticket files, including ICW-061, ICW-062, and ICW-063.
- Extend tracker validation to fail on duplicate task identities and malformed required metadata.
- Define the active search paths for current tickets, live trackers, requirements, accepted or proposed ADRs, and current or unresolved audits.
- Define archive locations: `docs/audits/archive/` for historical audit reports and `docs/tasks/tickets/archive/` for non-active ticket records.
- Define dispositions as distinct values: `Refuted`, `Duplicate`, `Superseded`, `Historical`, and `Unverified`.
- Archive only records whose substantive findings have a canonical replacement or explicit disposition. Preserve source content, fixed-point scope, revision, links, and unresolved claims.
- Create an archive manifest with source path, original identity, source revision, fixed point, disposition, canonical replacement, unresolved claims, and migration date.
- Reconcile status and title parity between every non-archived ticket and both live trackers.
- Detect active references to archived paths and retain discoverability through live indexes or the archive manifest.
- Preserve legacy files that cannot yet satisfy the canonical schema by recording them in the validator output and legacy manifest.

## Acceptance Criteria

- Every active ICW ticket has one canonical identity and exactly one tracker row.
- Duplicate ticket files either merge into a canonical ticket or clearly point to the canonical successor.
- Orphaned tickets have an explicit status and disposition.
- Every audit report and ticket has a disposition of active, canonical, archived, superseded, duplicate, refuted, or unverified.
- Archived audits reside under `docs/audits/archive/`; archived tickets reside under `docs/tasks/tickets/archive/`.
- Archived records retain their original identity and point to a canonical replacement or state why no replacement exists. Archived identities are never reused.
- The validation script detects duplicate YAML keys, duplicate identities, duplicate tracker rows, orphan files, status mismatches, missing required metadata, and active references to archived paths.
- The archive manifest records the fixed-point commit, inventory counts, source provenance, disposition, replacement links, unresolved claims, and intentionally skipped legacy files.
- The active search inventory excludes archived records while the live trackers or manifest provide a deterministic path to each archived artifact.
- The audit and task trackers no longer contain stale claims that contradict the current source without an explicit correction note.
- The fixed-point inventory reports zero unexplained orphans, zero duplicate identities, zero status mismatches, and zero active references to archived paths.

## Validation

- `pwsh -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- A deterministic PowerShell inventory script that reports duplicate IDs, duplicate YAML keys, tracker orphans, duplicate tracker rows, status mismatches, archive paths, and active references to archived paths.
- `git diff --check`

Current evidence at commit `267e8c13e5decafa9150d4141067700511139643`: five duplicate ticket identities remain in the fixed-point ticket inventory, and the validator reports `Validated 241 task file(s); skipped 5 legacy markdown file(s).` The validator does not yet enforce duplicate identities, duplicate YAML keys, tracker parity, archive paths, or active references. The supplied recovery workspace contains twelve additional untracked audit inputs and must not be merged into fixed-point counts without a manifest.

## Council Update, 2026-08-03

Reopen this task. Extend the inventory to every ticket file, `active-tasks.md`, and `task-tracker.md`. Record one canonical identity for each concern, preserve duplicate evidence, and correct stale status claims. Register ICW-188 and ICW-189 without creating new IDs.

Validation must report duplicate identities, orphaned files, duplicate tracker rows, stale status mismatches, and missing required metadata.

## Archive Migration Evidence, 2026-08-10

The deterministic inventory is `scripts/Inventory-DocumentationCorpus.ps1`.
It writes `docs/tasks/documentation-corpus-inventory.json` and `docs/tasks/documentation-corpus-inventory.md`.

The fixed point contains 108 audits, 245 tickets, and 58 handoffs.
The current tree contains 121 audits, 239 active ticket files, and 59 handoffs.
The migration archives five duplicate ticket files and preserves their original content.

Archived records and dispositions are listed in `docs/tasks/archive-manifest.md`.
The archive locations are `docs/audits/archive/` and `docs/tasks/tickets/archive/`.

The active validator now rejects duplicate frontmatter keys and duplicate active ticket identities.
It excludes documented archive directories from active task validation.
The validator reports 235 active task files validated and 5 legacy markdown files skipped.

The final inventory reports zero duplicate IDs, zero duplicate frontmatter keys, zero duplicate tracker rows, zero status mismatches, and zero active archive references.
The inventory records 14 untracked recovery inputs separately from fixed-point evidence.
Audit archive migration remains outside this execution scope and requires a later disposition pass.

## Audit Synthesis Update, 2026-08-10

The current-source audit synthesis confirms that this epic owns the documentation consistency and archiving work. The fixed-point inventory reproduces duplicate identities `ICW-065`, `ICW-098`, `ICW-099`, `ICW-100`, and `ICW-136`. The current active tracker also contains an obsolete `ICW-081` Done row that conflicts with this ticket and the current In Progress rows.

The archive phase must complete before any record leaves an active search path. Another agent must create the archive manifest, reconcile the fixed-point and recovery inventories, define redirects, extend validation, and archive only fully represented findings. The agent must preserve refuted and unverified claims as provenance rather than treating them as closed findings.

Do not create `ICW-352` as a competing owner. Use a child execution record only if archive migration requires a separate owner, status, and evidence trail after the reconciliation gates pass.

## Audit Synthesis Update, 2026-12-02

The latest deep-dive audit adds documentation and identity work to this epic.
The report confirms that ADR-0008 is absent from the ADR index.
ADR-0004 has conflicting status text and describes a frame pool that the current MainWindow path does not use.
Ticket records also duplicate ICW-005 and ICW-063 identities.
The prior ICW-305 tracker row called it orphaned, although both trackers list it.
ICW-104 overlaps its cache-eviction scope.
The audit also confirms that concurrent `PublishSnapshotAsync` callers do not await the active publish.
Assign that completion contract to the canonical ICW-063 ticket after identity reconciliation.
Reconcile these records without changing the historical status of completed work.
Keep the frame architecture decision under ICW-375.
The new live append and coordinator mechanisms use ICW-368 through ICW-374 and ICW-376.
The task validator passed 252 task files before these records were added.

## Viewport Audit Synthesis, 2026-12-02

The viewport MVP audit confirms that the consumer requirements already live under ICW-337.
Do not create duplicate feature tasks before the host matrix approves its consumers.
The audit corroborates ICW-129 and ICW-375, and its V-03, V-04, and V-05 claims map to ICW-369, ICW-372, and ICW-368.
The live-append audit also reports that pending travel and queued defects remain available after an interrupted row batch.
Keep that recovery detail as an acceptance question until a behavior test defines the commit contract.

The audit identifies stale status text for ICW-021 and ICW-028.
The active tracker now records both as Done, and ICW-028 points to the completed ICW-317 implementation.
ICW-363 remains Done.
The earlier full Core run stopped at 244/246 because the system drive lacked space.
A new full Core run passes 247/247 when temporary files use the D drive.

The audit also identifies stale completion text for ICW-110, ICW-141, and ICW-142, plus the ICW-022 status mismatch and ICW-104/305 overlap.
Reconcile each ticket, tracker row, and acceptance record before changing status.
The task validator already rejects duplicate frontmatter keys and duplicate task IDs.
It does not check whether Done evidence passes or whether status and next-step text agree.
It also does not enforce status parity between the ticket and both trackers.
At the pinned tree, the task board has 242 lines, MainWindow has 1,475 lines, and the corpus has 259 tickets, 128 audits, and 62 handoffs.
The prior audit's counts of 266 board lines, 1,653 source lines, 252 tickets, and 132 audits do not match the pinned tree.
Its 24 source-text reads across 9 test files and 26 delay matches do match the pinned tree.
The .NET SDK supplies the Windows symbol from the Windows target framework.
ICW-378 removes the redundant Debug-only override and passes Debug, Release, and focused downstream Windows tests.
ICW-377 records the CI feedback changes.
ICW-129 must validate the submodule test DLL before using it as a native build input.

## Viewport Audit Synthesis, 2026-12-02

The full synthesis report verifies 24 claims from the supplied viewport audit.
Eight claims are confirmed and 16 are partially confirmed.
It creates no duplicate viewport task because ICW-337 and its child tickets already own the accepted requirements.

ICW-377 adds a parallel quality job, job timeouts, and test hang limits.
ICW-378 removes the redundant Debug-only Windows symbol override.
Rendering Debug and Release builds pass, and the focused Windows renderer tests pass 23/23.
The full Windows suite passes 59/59.
The full Core suite passes 247/247 when temporary files use the D drive.

The audit's fixed-point source omits the required FastNoise DLL path.
The cited CI failure uses an earlier source commit.
The pinned submodule has a separate test DLL, but its runtime compatibility remains unverified.
Keep provisioning under ICW-129.

## External Production-Readiness Audit Synthesis, 2026-12-02

The synthesis verifies eight recommendations from the production-readiness audit. Existing tasks own the gaps, so this review creates no ICW key. ICW-341 now requires proof that materialized pixels reach the raster and records fixture provenance.

Reference parity and performance claims remain conditional on a named consumer, reference control, matched fixtures, and defined workload.

The council identified ambiguous boundary wording in ICW-349 and ADR-0007. The task records the discrepancy for reconciliation. This review changes no architecture decision or functional requirement.

The three-seat council review supports the existing ownership map. The synthesis and council reports record source evidence, open questions, and conditional gates.

The task validator passes 264 task files and skips 5 legacy markdown files. `git diff --check` passes with an existing line-ending warning for the pre-existing ICW-365 modification.

The canonical ICW-021 and ICW-028 rows record Done.
The stale duplicate ICW-028 row was removed because ICW-317 delivered the same frame-shell outcome.
ICW-019, ICW-110, ICW-141, ICW-142, and the ICW-104/ICW-305 ownership conflict remain for ticket-level reconciliation.
The task-hygiene council prompt exists, but its result file is missing from the recovery workspace.

## Validation Update, 2026-12-02

`pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passes 264 task files and skips 5 legacy markdown files.
`git diff --check` passes.
Git reports a line-ending warning for the unrelated working-copy change to `README.md`.
Next, reconcile remaining canonical task identities, status evidence, ADR status, and index coverage.

## Notes

This is a process-integrity task, not permission to delete findings casually. Preserve substantive evidence while choosing one canonical ticket per concern. The current ICW-305 cache-policy ticket is also being registered in the live trackers because its code finding remains valid.

Archive policy:

- Keep active search paths limited to current tickets, live trackers, current requirements, accepted or proposed ADRs, and current or unresolved audits.
- Never delete a record solely because it is old, duplicated, resolved, or refuted.
- Archive a record only after every substantive finding has a canonical replacement, requirement, ADR, or accepted synthesis record.
- Preserve original content and add a disposition record. Do not reuse an archived identity.
- Refuted and unverified claims remain distinct. A refuted claim records the evidence that disproves it. An unverified claim records the missing evidence.
- Do not archive the only source of a requirement, acceptance gate, runtime result, or unresolved risk.
- Move archive records in one inventory operation. Record before and after counts, duplicate identities, orphan files, tracker parity, and active references.

## Audit Synthesis Update, 2026-08-22

The private 2026-08-11 audit corpus was read directly from its external location.
Its files remain outside the repository and are represented only by aggregate provenance in the synthesis report.
Record the private recovery manifest as an untracked input during the next archive inventory.
Do not copy private filenames, source paths, or report prose into active repository records.

Handoff gates:

1. Pin the repository revision and produce separate fixed-point and untracked-input manifests.
2. Inventory ticket identities, duplicate YAML keys, tracker rows, orphan files, statuses, and active references.
3. Resolve canonical ownership and status drift before moving files.
4. Extend the validator and deterministic inventory checks.
5. Create redirects and the archive manifest before archive moves.
6. Move only eligible records, then rerun all inventory and validation checks.
7. Record the output, remaining blockers, and the next canonical task in the handoff.

## Related Tasks

- ICW-036: CI and nullable-enforcement baseline can host the validation gate once the reconciliation is complete.
- ICW-084: validator decomposition and test coverage.
- ICW-147: audit synthesis report and evidence workflow.

