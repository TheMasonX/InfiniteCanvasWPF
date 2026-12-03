---
id: ICW-028-retain-frame-visual-shell
key: ICW-028
title: Icw 028 Retain Frame Visual Shell
status: Done
type: Improvement
priority: P2
tags:
  - icw
  - task-tracker
dependsOn: []
related: []
links:
  - docs/tasks/README.md
created: 2026-07-25
updated: 2026-12-02
---

# ICW-028-retain-frame-visual-shell

## Summary

ICW-317 delivered the persistent frame shell and closed this task's implementation goal.

## Scope

- Replace per-frame root visual reconstruction with a persistent frame shell.
- Preserve the selected image and overlay visuals across frame updates.

## Acceptance Criteria

- `FramePresenter.Child` changes only when the shell attaches or closes.
- Frame updates change the existing image and overlay layers.
- Fast-scroll validation shows no frame-shell flash.

## Validation

- Core tests: 156/156 passed under ICW-317.
- Windows tests: 18/18 passed under ICW-317.
- App Release build: passed under ICW-317.
- Manual fast-scroll check: passed on 2026-08-04.

## Notes

- ICW-317 is the canonical implementation record.
- Annotation element pooling and selection animation continuity remain separate work.

## Related Tasks

- ICW-317.
- ICW-007.
