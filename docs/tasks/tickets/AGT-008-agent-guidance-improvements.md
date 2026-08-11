---
id: AGT-008
author: Copilot
key: AGT-008
title: Improve agent architecture guidance
status: Done
type: Improvement
priority: P2
tags:
  - agent-guidance
  - architecture
  - workflow
dependsOn: []
related:
  - AGT-007
links:
  - .github/agents/infinitecanvas.agent.md
  - docs/tasks/active-tasks.md
created: 2026-08-10
updated: 2026-08-10
---

## Summary

The agent instructions need stronger guidance for mature architecture. The audit recommends preserving existing seams, finding evidence before invention, favoring vertical slices, and requiring behavior evidence at completion.

## Scope

- Update the agent purpose statement.
- Add architecture preservation and evidence-before-invention rules.
- Add vertical-slice bias and conditional Sequential Thinking guidance.
- Classify work before implementation.
- Require behavior evidence, passed validation, and accurate tracker state before completion.

## Acceptance Criteria

- The agent prefers existing seams and completed integration slices.
- The workflow classifies work and searches existing repository evidence before new infrastructure.
- Sequential Thinking remains conditional for uncertain or cross-cutting work.
- Completion requires behavior evidence, passed validation, and an accurate tracker.
- The Fowler smell baseline remains unchanged.

## Validation

Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`

Result: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passes with 236 task files validated and 5 legacy markdown files skipped.

## Notes

This change updates agent behavior only. It does not change product architecture or functional requirements.

## Related Tasks

- AGT-007
