---
id: ICW-069-phased-sprint-plan
author: Copilot
key: ICW-069
title: Orchestrate the next evidence sprint
status: Done
type: Task
priority: P2
tags:
  - sprint-planning
  - task-tracker
dependsOn: []
related:
  - ICW-129
  - ICW-337
  - ICW-341
  - ICW-364
  - ICW-365
  - ICW-369
  - ICW-370
  - ICW-372
  - ICW-379
links:
  - docs/tasks/active-tasks.md
  - docs/tasks/task-tracker.md
  - docs/handoffs/2026-12-03-next-sprint-proof-first.md
  - docs/audits/council-review-next-sprint-26-12-03.md
created: 2026-07-25
updated: 2026-12-03
---

# ICW-069 - Orchestrate the next evidence sprint

## Summary

Define a bounded, evidence-first sprint from the current task state, recent audits, CI results, and user-owned worktree changes.

## Scope

- Review current in-progress tasks and declared dependencies.
- Set a sequence for CI, noise continuity, viewport integration, and manual acceptance checks.
- Record deferred work, blockers, evidence gates, and worktree constraints.
- Preserve existing user changes. Do not stage, commit, or push.

## Acceptance Criteria

- A sprint handoff records the objective, scope, task order, blockers, and exit criteria.
- A council report records independent findings and unresolved dissent.
- The plan distinguishes verified results from pending manual and remote checks.
- The task trackers record the completed plan and current evidence.

## Validation

- Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`
- Result: The task validator passes 264 task files and skips 5 legacy markdown files.
- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~BackgroundTileMaterializerTests`
- Result: 14/14 tests pass.
- Command: `git diff --check`
- Result: Passed after the sprint records landed. Git reports an existing line-ending notice for the ICW-365 ticket.

## Notes

- CI run 47041959945 passes native provisioning and all build, test, and benchmark steps. The whitespace gate fails on four audit lines. The worktree removes the trailing spaces.
- The remote CI run remains red until the correction reaches GitHub and a new run passes.
- The first consumer and its matrix approver remain unknown. Do not expand reusable viewport contracts before approval.
- Manual Windows acceptance and commit or push authorization remain open.

## Related Tasks

- ICW-129
- ICW-337
- ICW-341
- ICW-364
- ICW-365
- ICW-369
- ICW-370
- ICW-372
- ICW-379

## Sprint verification, 2026-12-03

Local sprint gates executed. Remote CI and the consumer approval matrix remain open. See [sprint evidence](../../handoffs/2026-12-03-next-sprint-proof-first.md#local-sprint-execution-2026-12-03).
