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
created: 2026-07-25
updated: 2026-08-10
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

