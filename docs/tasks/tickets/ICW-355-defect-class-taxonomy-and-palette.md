---
id: ICW-355
author: Copilot
key: ICW-355
title: Expand demo defect taxonomy to 16 classes with colorblind-safe palette mapping
status: Done
type: Task
priority: P1
tags:
  - defects
  - demo-data
  - colorblind
  - rendering
  - annotation-colors
dependsOn: []
related:
  - ICW-354
  - ICW-129
links:
  - docs/tasks/active-tasks.md
  - docs/requirements/functional-requirements-and-invariants.md
created: 2026-08-23
updated: 2026-08-23
---

# ICW-355 - Expand demo defect taxonomy to 16 classes with colorblind-safe palette mapping

## Summary

Add a richer demo defect taxonomy with 16 classes, a severity-based frequency falloff, and distinct colors chosen from the supplied colorblind-friendly palette reference. The goal is to make the demo data look realistic while keeping each defect class visually distinct and label-friendly.

## Scope

- Demo defect generation contracts and class definitions.
- Severity and frequency mapping for the 16 defect classes.
- Color assignment for each defect class using a colorblind-safe palette set.
- Deterministic generation and preview of the class distribution in the app demo scene.
- Annotation, label, and legend readability under the existing label-cap and selection model.

## Defect Class Distribution

- Stains / Patches: Low severity, Very Common, 25.0%
- Scratches: Low severity, Common, 20.0%
- Rust / Oxidation: Low to Medium severity, Common, 15.0%
- Dents: Medium severity, Occasional, 10.0%
- Roll Marks: Medium severity, Occasional, 7.0%
- Rolled-in Scale: High severity, Occasional, 5.0%
- Porosity: Medium severity, Rare, 4.0%
- Inclusions: High severity, Rare, 3.0%
- Stretcher Strains: Medium severity, Rare, 3.0%
- Blisters: Medium to High severity, Rare, 2.0%
- Orange Peel: Low severity, Rare, 2.0%
- Slivers: High severity, Very Rare, 1.0%
- Scabs: High severity, Very Rare, 1.0%
- Cracks: Critical severity, Very Rare, 1.0%
- Laps: Critical severity, Exceptionally Rare, 0.5%
- Seams: Critical severity, Exceptionally Rare, 0.5%

## Acceptance Criteria

- The demo generator produces 16 classes with the exact frequency distribution above.
- The class distribution follows a severity-weighted falloff where common classes are low severity and rare classes become more severe.
- Members of the palette are clearly distinguishable for human review and are chosen from the supplied colorblind-friendly palette reference.
- Colors remain readable on the current annotation overlay, defect layer, and label surfaces.
- The distribution is stable and deterministic for repeated demo generation runs without changing the underlying random seed policy.
- The class taxonomy can be used directly by the label-ranking work in ICW-354 without requiring a separate conversion layer.

## Validation

- Command: `dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --no-restore --filter "FullyQualifiedName~DefectClassCatalog|FullyQualifiedName~GenerateSet_UsesCanonicalDefectClassesDeterministically"`
- Result: 3/3 focused tests pass. Full Core validation passes 245/245, and the Release solution build passes with 0 warnings and 0 errors.

## Notes

- The implementation uses one canonical public catalog and cumulative weighted selection. The existing master seed and per-tile annotation seed formula remain unchanged.
- The catalog contains 16 unique classes, 16 unique palette colors, frequencies totaling 100 percent, and severity values used by annotation metrics.
- The focused frequency test samples 200,000 deterministic selections and verifies each class within 0.35 percentage points of its configured frequency.

- The palette should derive from the supplied colorblind-friendly palette reference at https://mk.bcgsc.ca/colorblind/palettes.mhtml and match the supplied visual reference in the user request.
- The distribution is intentionally severity-weighted, with a few very severe defects occurring much less often but staying highly prominent when selected.
- The class names and relative severities should be treated as the canonical inventory for the demo scene and used consistently across generation, labels, and reporting.
- Keep the generator deterministic and avoid tieing the class distribution to UI frame timing or label-cap churn.

## Related Tasks

- ICW-354
- ICW-129
- REQ-001
