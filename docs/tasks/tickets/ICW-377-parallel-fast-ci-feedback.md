---
id: ICW-377-parallel-fast-ci-feedback
author: Copilot
key: ICW-377
title: Run fast CI checks in parallel and bound test hangs
status: Done
type: Improvement
priority: P2
tags:
  - ci
  - test-feedback
  - timeout
dependsOn: []
related:
  - ICW-036
  - ICW-332
links:
  - .github/workflows/ci.yml
  - scripts/Validate-TaskTracker.ps1
created: 2026-12-02
updated: 2026-12-02
---

# Run fast CI checks in parallel and bound test hangs

## Summary

The workflow ran task and whitespace checks after the solution build and tests.
A build failure hid those results.
The test host also had no short hang limit.

## Scope

- Run task validation and whitespace checks in a separate quality job.
- Set an upper time limit for each workflow job.
- Stop a test host after a five-minute hang.

## Acceptance Criteria

- Tracker validation and whitespace checks run independently of the solution build.
- The build job has a bounded duration.
- Core and Windows test jobs terminate a hanging test host after five minutes.
- The workflow keeps the existing build and test commands.

## Validation

- `dotnet test --help` confirms `--blame-hang-timeout` and `--blame-hang-dump-type`.
- Parse `.github/workflows/ci.yml` as YAML.
- Run `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks`.
- Run `git diff --check`.
- Result: The CLI options are supported. YAML parsing, tracker validation, and whitespace checks pass.

## Notes

- This change improves feedback but does not provision the missing FastNoise native DLL.
- ICW-129 remains the owner of native DLL provisioning.
- Five minutes is a per-test hang threshold. The workflow job timeout is thirty minutes.
