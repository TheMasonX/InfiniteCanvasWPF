# ICW-081 Documentation Consistency and Archive Handoff

Date: 2026-08-10
Status: Partially complete
Owner: Next documentation and task-hygiene agent
Source revision: 267e8c13e5decafa9150d4141067700511139643

## Purpose

Complete the ICW-081 epic. Make planning records consistent, searchable, and traceable.

Keep one canonical active record for each current concern. Archive historical records without deleting evidence.

Do not create ICW-352 as a competing owner. Create a child record only if archive migration needs a separate owner, status, and evidence trail.

This handoff defines the execution scope. It does not claim that the archive migration is complete.

The final inventory reports zero duplicate IDs, zero duplicate frontmatter keys, zero duplicate tracker rows, zero status mismatches, and zero active archive references.
The inventory records 14 untracked recovery inputs separately from fixed-point evidence.
Audit archive migration remains outside this execution scope and requires a later disposition pass.

## Starting Evidence

The fixed-point inventory contains 108 audit documents, 245 ticket files, and 58 handoff documents.

The recovery workspace contains 120 audit documents. It includes twelve untracked audit and handoff inputs. Keep these inputs separate from fixed-point counts until a manifest records their provenance.

The fixed-point ticket inventory contains duplicate identities for ICW-065, ICW-098, ICW-099, ICW-100, and ICW-136.

The current validator reports `Validated 241 task file(s); skipped 5 legacy markdown file(s).` This result checks schema fields and enum values. It does not check corpus consistency.

An obsolete `ICW-081` Done row existed in `docs/tasks/active-tasks.md`. The active row, ticket, and task log now use In Progress.

## Required Work

1. Pin the source revision and create two manifests.

   - Fixed-point manifest: tracked files and counts at `267e8c13e5decafa9150d4141067700511139643`.
   - Recovery-input manifest: untracked files, source paths, supplied dates, and review status.

2. Inventory all task surfaces.

   - `docs/tasks/tickets/`
   - `docs/tasks/active-tasks.md`
   - `docs/tasks/task-tracker.md`
   - `docs/audits/`
   - `docs/handoffs/`
   - `docs/requirements/`
   - `docs/ADR/`

3. Detect and report these conditions.

   - Duplicate ticket IDs.
   - Duplicate YAML keys inside one frontmatter block.
   - Duplicate tracker rows.
   - Ticket files missing from either live tracker.
   - Tracker rows missing a ticket file.
   - Ticket status and tracker status mismatches.
   - Missing required metadata.
   - Active references to archived paths.
   - Audit and handoff records without a disposition.

4. Assign canonical ownership.

   - Keep one canonical ticket for each substantive concern.
   - Link duplicate and superseded records to the canonical ticket.
   - Preserve refuted claims with the evidence that disproves them.
   - Preserve unverified claims with the missing evidence request.
   - Never reuse an archived identity.

5. Define the active search path.

   Active search paths contain current tickets, live trackers, current requirements, accepted or proposed ADRs, and current or unresolved audits.

   Archived records must not appear in active triage results. Live trackers or the archive manifest must link to every archived record.

6. Create archive locations and metadata.

   - `docs/audits/archive/`
   - `docs/tasks/tickets/archive/`
   - A manifest with the source path, original identity, source revision, fixed point, disposition, canonical replacement, unresolved claims, and migration date.

   Use these distinct dispositions: `Refuted`, `Duplicate`, `Superseded`, `Historical`, and `Unverified`.

7. Define archive eligibility.

   Archive a record only when every substantive finding has a canonical replacement in a ticket, requirement, ADR, or accepted audit synthesis.

   Do not archive the only source for a requirement, acceptance gate, runtime result, or unresolved risk.

   Preserve original content and add a redirect or disposition record.

8. Extend validation.

   Update `scripts/Validate-TaskTracker.ps1`, or add a deterministic companion inventory script, to enforce the conditions in step 3.

   Keep legacy-file handling explicit. Record intentionally skipped legacy files in the validator output and manifest.

9. Run one archive migration.

   Record before and after counts. Record duplicate identities, orphan files, tracker parity, status mismatches, and active archived references before and after the move.

10. Publish evidence.

   Update ICW-081, both live trackers, the requirements registry, the archive manifest, and this handoff.

## Acceptance Gates

- Every non-archived ticket has one unique identity and one canonical row in both live trackers.
- Duplicate YAML keys fail validation.
- Duplicate identities fail validation.
- Tracker status and title match the canonical ticket.
- Every ticket and audit has a disposition. Use `Refuted`, `Duplicate`, `Superseded`, `Historical`, or `Unverified` for archived records.
- Every archived record has a canonical replacement or an explicit reason for no replacement.
- Archived records use the documented archive paths.
- Archived identities are never reused.
- No active record links to an archived path without an intentional manifest or redirect reference.
- A reviewer can reach every historical artifact from a live tracker or the archive manifest.
- The validator reports zero unexplained orphans, duplicate identities, duplicate frontmatter keys, tracker mismatches, and active archived references.
- The evidence records the fixed point, counts, validator output, archive manifest, and skipped legacy files.

## Validation Commands

Run from the repository root.

```powershell
pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks

git diff --check
```

Run the deterministic inventory command or script added by this task.

Record the complete output in the ICW-081 ticket and handoff.

## Constraints

Do not delete historical audit or ticket content.

Do not mix recovery inputs with fixed-point evidence.

Do not create a second major task for the same documentation boundary.

Do not mark an unverified claim as resolved.

Do not treat a schema smoke check as proof of tracker parity or archive safety.

## Recommended Order

1. Produce the manifests.
2. Inventory identities, frontmatter, tracker parity, dispositions, and active references.
3. Resolve identity and status drift.
4. Extend validation and run the deterministic inventory.
5. Create redirects and the archive manifest.
6. Archive eligible records.
7. Rerun all inventory checks.
8. Update trackers, requirements, and this handoff with evidence.
9. Record remaining blockers and the next task.
