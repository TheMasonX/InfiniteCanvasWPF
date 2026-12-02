---
id: ICW-354
author: Copilot
key: ICW-354
title: Weight defect classes for label stability and critical-defect prioritization
status: Proposed
type: Task
priority: P1
tags:
  - defects
  - annotation-labels
  - demo-data
  - severity
  - label-ranking
dependsOn: []
related:
  - ICW-355
  - ICW-347
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-354 - Weight defect classes for label stability and critical-defect prioritization

## Summary

Add a weighted defect-class priority model so a few severe defects dominate label selection when the label cap is reached. This should keep the most critical defects visible while allowing lower-severity periphery defects to rotate in and out near the label limit.

## Scope

- Defect class generation and severity model in the demo-data pipeline.
- Annotation ranking and label selection under capped label counts.
- Label stability behavior when moderate defects jostle near the limit.
- Any UI or presenter code that orders defects for display and tooltip prioritization.

## Acceptance Criteria

- Defect classes include a severity-weight signal that is stronger than simple frequency alone.
- Critical and high-severity classes remain favored in the label set when the cap is reached.
- A small number of major defects remain stable as the selected label set while minor peripheral defects rotate around them.
- Moderate-severity defects near the label limit can swap more freely without displacing the most critical classes.
- The weight model remains deterministic and testable for demo generation.

## Validation

- Command: pending implementation slice
- Result: not yet executed, because this is a planning-only durable task record

## Notes

- This task is grounded in the requirement to preserve label stability for the most severe defects while allowing periphery churn.
- The expected behavior is not a flat severity sort; it is a blended priority model where severe classes keep a strong weight and only the lower-risk edge of the label pool rotates.
- This should be validated with a cap-limited label scenario where many moderate defects compete near the cutoff.
- The implementation should avoid random churn in the highest-priority defects across small camera motions or minor reordering events.

## Related Tasks

- ICW-355
- ICW-347
- REQ-001
