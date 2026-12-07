---
id: ICW-411
author: Copilot
key: ICW-411
title: Triage open SonarCloud findings on main
status: In Progress
type: Improvement
priority: P2
tags:
  - sonarcloud
  - triage
  - maintainability
dependsOn: []
related:
  - ICW-406
  - ICW-407
  - ICW-408
  - ICW-410
links:
  - docs/sonarcloud/sonar-cloud-scan_12-6-26.txt
  - docs/tasks/tickets/ICW-406-sonarcloud-low-risk-cleanup.md
  - docs/tasks/tickets/ICW-407-sonarcloud-complexity-refactors.md
  - docs/tasks/tickets/ICW-408-tile-contract-sonarcloud-findings.md
created: 2026-12-06
updated: 2026-12-06
---

# ICW-411 - Triage open SonarCloud findings on main

## Summary

The existing SonarCloud main branch issue list contains 209 open or confirmed findings. Review them against local code before treating them as bugs.

## Scope

- App, Controls, Core, Rendering, and Spatial source.
- Tests and validation scripts.
- FastNoise2 submodule findings.
- Existing SonarCloud issue lists and saved reports.

## Acceptance Criteria

- Classify findings as valid defects, maintainability work, intentional behavior, stale results, or upstream-owned issues.
- Prioritize reliability and security defects before style findings.
- Mark only verified false positives and include a code-based reason.
- Group related findings into tracked tasks and retain their cloud rule identifiers.
- Do not change upstream submodule code without an explicit project ownership decision.

## Validation

- Command: `sonar list issues --project TheMasonX_InfiniteCanvasWPF --branch main --statuses OPEN,CONFIRMED --format table --page-size 500`
- Result: 209 findings. Severity counts are 1 blocker, 27 critical, 112 major, 68 minor, and 1 info.

## Notes

- The list includes source, test, script, and submodule findings.
- Several recommendations are not confirmed defects. Examples include exact equality against a migration sentinel and snapshots required during collection mutation.
- The list query reads existing issues. It does not submit source code or start an analysis.
- Marked four main-branch findings as false positive with comments. These cover the migration sentinel, region-corner selection, and camera-offset change detection.
- Marked two pull request 2 findings as false positive with comments. These cover the migration sentinel and the shutdown key snapshot.
- Re-queried SonarCloud after the updates. Main has 205 open or confirmed findings, and pull request 2 has 9.
- Kept the viewport-bounds equality findings open because their tolerance behavior needs separate review.

## Related Tasks

- ICW-406
- ICW-407
- ICW-408
- ICW-410
