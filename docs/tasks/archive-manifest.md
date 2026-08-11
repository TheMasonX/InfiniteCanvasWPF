# ICW-081 Archive Manifest

Migration date: 2026-08-10
Fixed point: `267e8c13e5decafa9150d4141067700511139643`
Migration owner: ICW-081

This manifest preserves the source path and identity for every migrated record.
The inventory reports the before and after corpus counts in `docs/tasks/documentation-corpus-inventory.md`.

## Dispositions

Use only these archive dispositions: `Refuted`, `Duplicate`, `Superseded`, `Historical`, and `Unverified`.

## Ticket Records

| Archived path | Original identity | Source path | Disposition | Canonical replacement | Unresolved claims |
| --- | --- | --- | --- | --- | --- |
| `docs/tasks/tickets/archive/ICW-065-spatial-tests-and-docs.md` | ICW-065 | `docs/tasks/tickets/ICW-065-spatial-tests-and-docs.md` | Historical | None | Proposed spatial test work remains historical and has no active owner at this fixed point. |
| `docs/tasks/tickets/archive/ICW-098-finish-or-remove-scrollbar-slice.md` | ICW-098 | `docs/tasks/tickets/ICW-098-finish-or-remove-scrollbar-slice.md` | Superseded | ICW-065 | The active camera-native scrollbar work is owned by ICW-065. |
| `docs/tasks/tickets/archive/ICW-099-serilog-eventlog-startup-fallback.md` | ICW-099 | `docs/tasks/tickets/ICW-099-serilog-eventlog-startup-fallback.md` | Superseded | ICW-014 | The ticket records a stale claim and retains residual verification uncertainty. |
| `docs/tasks/tickets/archive/ICW-100-reconcile-duplicate-ticket-ids.md` | ICW-100 | `docs/tasks/tickets/ICW-100-reconcile-duplicate-ticket-ids.md` | Superseded | ICW-081 | ICW-081 is the canonical documentation consistency owner. |
| `docs/tasks/tickets/archive/ICW-136-debounce-background-sliders.md` | ICW-136 | `docs/tasks/tickets/ICW-136-debounce-background-sliders.md` | Unverified | None | Product intent and a canonical replacement remain unverified. Preserve the request without marking it resolved. |
| `docs/tasks/tickets/archive/ICW-064-spatial-boundary-semantics.md` | ICW-064 | `docs/tasks/tickets/ICW-064-spatial-boundary-semantics.md` | Superseded | ICW-033 | The legacy spatial-boundary record has no canonical frontmatter and its concern is owned by ICW-033. |

## Archive Rules

- Preserve original ticket content.
- Keep archived identities reserved.
- Keep archived records out of active ticket inventory.
- Link every archived record from this manifest or a live canonical record.
- Reopen an archived record only by creating a new identity with an explicit decision.

## Audit Records

No audit report moved during the 2026-08-10 migration.

The deterministic duplicate scan found no byte-identical audit reports.
The historical synthesis reports remain cited by live tickets, trackers, handoffs, and later audits.
Those citations preserve provenance and do not establish that the reports are superseded.
Keep the audit corpus active until a later review assigns a disposition to each report and creates redirects for every retained citation.