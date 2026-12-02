---
id: AGT-010
author: Copilot
key: AGT-010
title: Require edit tool explanation metadata
status: Done
type: Improvement
priority: P2
tags:
  - agent-guidance
  - workflow
  - documentation
dependsOn: []
related:
  - AGT-008
links:
  - .github/agents/infinitecanvas.agent.md
  - docs/tasks/active-tasks.md
created: 2026-08-23
updated: 2026-08-23
---

## Summary

Documentation edits can fail before application when an edit tool call omits its required explanation field.

## Scope

- Add an edit-tool contract to the InfiniteCanvas Agent instructions.
- Require all mandatory edit-tool arguments.
- Resend a rejected narrow edit with missing metadata before changing scope.

## Acceptance Criteria

- The agent instructions name the required `explanation` field.
- The instructions cover `apply_patch` and other edit tools.
- The instructions preserve narrow retry behavior after metadata rejection.

## Validation

Command: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`

Result: `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passes with 247 task files validated and 5 legacy markdown files skipped.

## Notes

This change updates agent behavior only. It does not change product architecture or functional requirements.

## Related Tasks

- AGT-008