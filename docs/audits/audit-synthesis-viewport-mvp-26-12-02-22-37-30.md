# Viewport MVP Audit Synthesis

**Description:** Verify the supplied viewport MVP and agentic-readiness audit against the pinned source and task records. Record existing task coverage and the safe changes completed during this review.
**Repo:** `TheMasonX/InfiniteCanvasWPF`
**Fixed point:** `9737722772af04f98a03ddc7107b68e6f81e9f95`
**Latest commit:** `9737722772af04f98a03ddc7107b68e6f81e9f95` - `docs(audit): correct pinned CI workflow source link`
**ID Hash:** `viewport-synthesis-9737722-26-12-02`
**Author:** Copilot
**Timestamp:** 2026-12-02 22:37 US Central
**Review mode:** full reconciliation
**Scope:** The supplied viewport audit, its 24 claims, source and task evidence at the fixed point, existing requirements, and safe high-ROI task or CI changes.

## Executive Summary

This review examined 24 claims from the supplied audit. Eight claims are confirmed and 16 are partially confirmed. Nineteen claims have an accepted task disposition, four are deferred, and one proposed region-notification requirement is rejected. Severity ranges from P1 to P3.

The audit correctly identifies a missing FastNoise DLL at the configured path, but the cited failing CI run uses an earlier source commit. A test DLL exists in the pinned submodule, but its compatibility with the expected runtime asset remains unproven. ICW-129 remains the owner.

The safe changes add parallel CI quality checks, bound workflow and test hangs, and remove a redundant Debug-only `WINDOWS` define. The Rendering Debug and Release builds and focused Windows tests pass. The full Core suite passes 247/247 when temporary files use the D drive.

The viewport gaps remain covered by ICW-337 and its existing child tasks. The audit does not justify duplicate feature tasks. The claim that region selection requires a change notification is rejected because the requirement does not specify that event.

## Review Method and Coverage

The review uses full reconciliation. It treats the user-supplied audit as an untracked input, not as evidence from the fixed-point tree. It checks claims against source, tests, requirements, task records, the CI workflow, and independent council results.

The fixed-point source differs from the cited CI run at `af021eda` only in the corrected audit link. The run does not prove a build failure at the fixed point. The review does not use uncommitted source edits as fixed-point evidence.

The review did not reproduce concurrency failures, validate the submodule DLL at runtime, run CI on GitHub, collect benchmark runtime data, or implement viewport features. The task-hygiene seat prompt exists in the recovery workspace, but its result file is absent. Its reported ICW-368 priority recommendation appears only in the session summary and is not independently replayable from that workspace.

The review confirms source structure and records focused local validation after the safe changes. It does not claim that CI is clean until a new clean-checkout run passes with a verified FastNoise asset.

## Table of Findings

| ID | Short name | Axis | Disposition | Verification | Severity | Confidence | Task | Sources |
| --- | --- | --- | --- | --- | --- | --- | --- | --- |
| F-001 | FastNoise asset path | Spec | Update | Partially confirmed | P1 | 90% | ICW-129 | S1, S4, S5, S12, S15 |
| F-002 | Frame handoff contract | Spec | Update | Partially confirmed | P2 | 99% | ICW-375 | S1, S6, S7, S11 |
| F-003 | Coordinator disposal | Spec | Keep | Confirmed | P2 | 96% | ICW-369 | S1, S8, S10, S11 |
| F-004 | Coalescer retirement | Spec | Keep | Confirmed | P2 | 88% | ICW-372 | S1, S9, S10, S11 |
| F-005 | Live append recovery | Spec | Update | Partially confirmed | P3 | 90% | ICW-368 | S1, S7, S10, S11 |
| F-006 | Windows platform define | Standards | Close | Confirmed | P3 | 98% | ICW-378 | S1, S4, S14, S18 |
| F-007 | ICW-363 test outcome | Standards | Update | Partially confirmed | P3 | 99% | ICW-363 | S1, S11, S18 |
| F-008 | Tracker consistency | Standards | Update | Partially confirmed | P3 | 95% | ICW-081 | S1, S11, S12 |
| F-009 | CI check ordering | Standards | Close | Confirmed | P2 | 99% | ICW-377 | S1, S5, S18 |
| F-010 | CI hang bounds | Standards | Close | Confirmed | P2 | 99% | ICW-377 | S1, S5, S18 |
| F-011 | Coverage collection | Standards | Defer | Confirmed | P3 | 99% | None | S1, S5, S12 |
| F-012 | Quality gate omissions | Standards | Defer | Partially confirmed | P3 | 98% | ICW-036, ICW-084 | S1, S5, S14 |
| F-013 | Source-text test coupling | Standards | Defer | Partially confirmed | P2 | 80% | ICW-022 | S1, S10, S12 |
| F-014 | Delay-based race tests | Standards | Keep | Partially confirmed | P2 | 85% | ICW-369 to ICW-373 | S1, S8, S9, S10, S11 |
| F-015 | Benchmark execution in CI | Standards | Keep | Confirmed | P3 | 99% | ICW-347 | S1, S5, S12 |
| F-016 | Semantic task validation | Standards | Update | Partially confirmed | P2 | 99% | ICW-081 | S1, S11, S13 |
| F-017 | Corpus context cost | Standards | Defer | Partially confirmed | P3 | 95% | ICW-081 | S1, S11 |
| F-018 | Viewport area and fit model | Spec | Keep | Confirmed | P1 | 95% | ICW-337 | S1, S3, S6, S7, S16 |
| F-019 | Bounded interaction options | Spec | Keep | Partially confirmed | P1 | 95% | ICW-313, ICW-337 | S1, S3, S10, S12, S16 |
| F-020 | Shared frame context | Spec | Keep | Partially confirmed | P1 | 96% | ICW-337, ICW-339 | S1, S3, S6, S10, S16 |
| F-021 | Mapping and feature layers | Spec | Keep | Partially confirmed | P1 | 93% | ICW-337, ICW-340, ICW-343 | S1, S3, S6, S7, S16 |
| F-022 | Region notification request | Spec | Reject | Partially confirmed | P2 | 99% | None | S1, S3, S10, S16 |
| F-023 | Sample-type isolation | Spec | Keep | Confirmed | P1 | 96% | ICW-343 | S1, S3, S7, S12, S16 |
| F-024 | Runtime annotation evidence | Spec | Keep | Partially confirmed | P1 | 99% | ICW-347 | S1, S12, S16 |

## Findings

### F-001 FastNoise asset path

**Axis:** Spec  
**Provenance:** Correction  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 90%. The project copy declarations and workflow are direct evidence, but the cited failure occurred at `af021eda`, not the fixed point.
**Origin:** V-01, S1.

The projects require `inc/FastNoise2/bin/FastNoise.dll`, and the workflow does not provision that path. The pinned submodule has a different DLL under its test folder. The two binaries differ, and runtime compatibility remains unverified. Keep native asset provisioning under ICW-129. Keep ICW-335 Done for managed submodule checkout.

The CI seat corrected the earlier synthesis wording. The pinned tree lacks the required-path DLL, not every DLL. Do not copy the test DLL into production until API and runtime compatibility pass.

**Rationale:** [Rendering project](../../src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj#L12), [App project](../../src/InfiniteCanvas.App/InfiniteCanvas.App.csproj#L19), [Core test project](../../tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj#L36), and [CI workflow](../../.github/workflows/ci.yml#L16) name the required asset or checkout path. The CI seat recorded the candidate DLL's size and hash mismatch in S15.
**Counter-evidence and deduplication:** Recursive submodule checkout supplies managed bindings. It does not populate the configured native DLL path. The run at `af021eda` does not prove failure at the fixed point.
**Recommendation and validation:** ICW-129 must choose a pinned asset source, prove compatibility, and pass a clean-checkout build and test run.
**Related artifacts:** ICW-129, ICW-335, and ICW-377.
**Finding sources:** S1, S4, S5, S12, S15.

### F-002 Frame handoff contract

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P2  
**Confidence:** 99%. The production path and pool implementation differ directly, but no matched performance evidence exists.
**Origin:** V-02, S1.

The production publish path creates a frozen `WriteableBitmap` copy. ADR-0004 and ICW-318 describe a composition-fenced pool. This confirms a contract mismatch. It does not prove that the copy causes a performance regression.

**Rationale:** [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L731) copies the bitmap. [FrameBufferPool.Windows.cs](../../src/InfiniteCanvas.Rendering/FrameBufferPool.Windows.cs) contains the pool. ICW-375 owns the current-path decision.
**Counter-evidence and deduplication:** The pool tests verify the helper, not production integration. The audit measured no matched frame performance.
**Recommendation and validation:** ICW-375 must document the selected contract. Any performance choice requires matched Release measurements and compositor-safe reuse evidence.
**Related artifacts:** ICW-318, ICW-375, ADR-0004.
**Finding sources:** S1, S6, S7, S11.

### F-003 Coordinator disposal

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 96%. The disposal ordering is visible in source, but no race reproduction ran at the fixed point.
**Origin:** V-03, S1.

The coordinator cancels and disposes its cancellation source before it closes admission. A second disposal can also reach the disposed source. The mechanism matches ICW-369 from the prior audit synthesis.

**Rationale:** [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs#L461) shows the disposal sequence.
**Counter-evidence and deduplication:** No new task is needed. The prior audit assigned the same lifecycle mechanism to ICW-369.
**Recommendation and validation:** Keep ICW-369. Add deterministic request-versus-dispose and repeated-dispose tests before changing the implementation.
**Related artifacts:** ICW-369.
**Finding sources:** S1, S8, S10, S11.

### F-004 Coalescer retirement

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 88%. The request and worker-exit protocol supports the lost-wakeup mechanism, but no deterministic reproduction ran.
**Origin:** V-04, S1.

A request can arrive after the worker decides to exit and before its task reports completion. The request can then receive the retiring task without starting a new worker. ICW-372 already owns this mechanism.

**Rationale:** [CoalescingAsyncAction.cs](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L22) and [its worker loop](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs#L69) contain the request and retirement protocol.
**Counter-evidence and deduplication:** This is the same worker-exit boundary already assigned to ICW-372.
**Recommendation and validation:** Keep ICW-372. Test a request at the retirement boundary and prove that accepted work executes once.
**Related artifacts:** ICW-372.
**Finding sources:** S1, S9, S10, S11.

### F-005 Live append recovery

**Axis:** Spec  
**Provenance:** Extension  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 90%. Row mutations precede batch publication, while pending rows and queued defects remain available for a later successful tick.
**Origin:** V-05, S1.

Live append mutates row and tile state inside its loop. Bounds, revisions, and scene notification publish after the loop. An interrupted append can expose incomplete derived state until a later successful tick. No user-visible failure was reproduced.

**Rationale:** [AppendLiveRowAsync](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L480) contains row mutation and later publication. ICW-368 now records the recovery detail and has P3 priority.
**Counter-evidence and deduplication:** Pending travel and queued defects remain after interruption, so a later successful tick may converge state. This lowers urgency but does not define the commit contract.
**Recommendation and validation:** Keep ICW-368. Define atomic batch or consistent per-row semantics and test interruption after one row.
**Related artifacts:** ICW-368 and the live append invariant in [functional requirements](../requirements/functional-requirements-and-invariants.md).
**Finding sources:** S1, S7, S10, S11.

### F-006 Windows platform define

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Close  
**Verification:** Confirmed  
**Severity:** P3  
**Confidence:** 98%. SDK platform-symbol generation and Debug, Release, and downstream test results support the correction.
**Origin:** V-06, S1.

The `WINDOWS` project override applied only to Debug. The SDK generates platform constants from the Windows target framework. The override was redundant and has been removed under ICW-378.

**Rationale:** [Rendering project](../../src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj#L34) contains the former conditional define in the fixed-point tree. Rendering Debug and Release builds pass after its removal.
**Counter-evidence and deduplication:** The audit suggested a separate symbol assertion. No missing symbol defect remains, and the focused Windows renderer tests pass.
**Recommendation and validation:** Close ICW-378 with Debug, Release, and focused downstream Windows test evidence.
**Related artifacts:** ICW-378.
**Finding sources:** S1, S4, S14, S18.

### F-007 ICW-363 test outcome

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 99%. The ticket records both the disk-limited run and the later full pass.
**Origin:** V-07, S1.

The earlier Core result stopped at 244/246 because the system drive lacked space for temporary files. With `TEMP` and `TMP` on D, the full Core suite passed 247/247. ICW-363 remains Done.

**Rationale:** [ICW-363 validation](../tasks/tickets/ICW-363-maximum-label-severity-filter.md#L51) records both results. The [active task row](../tasks/active-tasks.md#L26) records the passing result.
**Counter-evidence and deduplication:** The two failures were environment write failures, not demonstrated product failures. The follow-up run supersedes the earlier incomplete validation.
**Recommendation and validation:** Keep ICW-363 Done and retain the environment explanation and 247/247 result.
**Related artifacts:** ICW-363 and ICW-081.
**Finding sources:** S1, S11, S18.

### F-008 Tracker consistency

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 95%. Direct tracker evidence confirms selected status conflicts, but the audit inspected only part of the board.
**Origin:** V-08, S1.

The canonical ICW-021 and ICW-028 rows now record completion. The stale duplicate ICW-028 row was removed because ICW-317 delivered the same frame-shell outcome. Other status and next-step conflicts remain for ICW-019, ICW-110, ICW-141, and ICW-142. ICW-104 and ICW-305 still need one cache-policy owner.

**Rationale:** The canonical [ICW-028 row](../tasks/active-tasks.md#L124) and [ICW-317 ticket](../tasks/tickets/ICW-317-persistent-frame-shell.md) record the completed implementation. ICW-081 owns remaining tracker reconciliation.
**Counter-evidence and deduplication:** The audit read only the first part of the board. The review does not assume every apparent status mismatch is safe to close.
**Recommendation and validation:** Update ICW-081 with these remaining records. Reconcile each ticket and acceptance outcome before changing status.
**Related artifacts:** ICW-081, ICW-021, ICW-028, ICW-317, ICW-104, and ICW-305.
**Finding sources:** S1, S11, S12.

### F-009 CI check ordering

**Axis:** Standards  
**Provenance:** Net-new  
**Task disposition:** Close  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 99%. The fixed-point workflow places the inexpensive checks after build and test steps.
**Origin:** A-01, S1.

The workflow ran build and tests before task validation and whitespace checks. A build failure could hide those independent results. ICW-377 moved the quality checks into a parallel job.

**Rationale:** The [CI workflow](../../.github/workflows/ci.yml#L11) now defines separate jobs. The workflow parsed, and the tracker and whitespace checks passed.
**Counter-evidence and deduplication:** No GitHub Actions run validated remote execution. The local YAML and command checks confirm structure, not CI service behavior.
**Recommendation and validation:** Keep ICW-377 Done and verify the next remote run.
**Related artifacts:** ICW-377, ICW-036, and ICW-332.
**Finding sources:** S1, S5, S18.

### F-010 CI hang bounds

**Axis:** Standards  
**Provenance:** Net-new  
**Task disposition:** Close  
**Verification:** Confirmed  
**Severity:** P2  
**Confidence:** 99%. The fixed-point workflow has no job timeout or test hang options.
**Origin:** A-02, S1.

The prior test steps had no targeted hang diagnostics or job timeout. ICW-377 adds a five-minute per-test hang limit and a thirty-minute job timeout.

**Rationale:** The [CI workflow](../../.github/workflows/ci.yml) and [ICW-377 acceptance criteria](../tasks/tickets/ICW-377-parallel-fast-ci-feedback.md) record the change. The installed `dotnet test` help confirms the options.
**Counter-evidence and deduplication:** The thresholds have not been calibrated from remote duration data. The selected values bound hangs without changing test assertions.
**Recommendation and validation:** Keep ICW-377 Done. Review the limits if remote runs show false timeouts.
**Related artifacts:** ICW-377.
**Finding sources:** S1, S5, S18.

### F-011 Coverage collection

**Axis:** Standards  
**Provenance:** Net-new  
**Task disposition:** Defer  
**Verification:** Confirmed  
**Severity:** P3  
**Confidence:** 99%. The test projects reference coverlet, while the fixed-point CI commands omit collection.
**Origin:** A-03, S1.

CI does not collect coverage. The audit does not identify a coverage threshold or a decision that makes coverage reporting a release gate.

**Rationale:** The [CI test steps](../../.github/workflows/ci.yml#L33) omit `--collect`.
**Counter-evidence and deduplication:** A package reference alone does not establish a required coverage artifact.
**Recommendation and validation:** Defer coverage collection until maintainers define its reporting and retention value.
**Related artifacts:** ICW-036 and ICW-084.
**Finding sources:** S1, S5, S12.

### F-012 Quality gate omissions

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Defer  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 98%. Several configuration files are absent, but the audit incorrectly claims that analyzer and warnings-as-errors configuration is absent.
**Origin:** A-04, S1.

The repository lacks `.editorconfig`, `global.json`, `Directory.Packages.props`, and a format check. However, `Directory.Build.props` enables analyzers, AnalysisLevel 10.0, nullable analysis, and nullable warnings as errors.

**Rationale:** [Directory.Build.props](../../Directory.Build.props#L3) disproves the broad analyzer claim. The fixed-point [CI workflow](../../.github/workflows/ci.yml) uses a floating SDK version and has no format check.
**Counter-evidence and deduplication:** Missing configuration does not prove a user-facing defect. These changes need a maintenance decision and baseline.
**Recommendation and validation:** Defer broad tooling changes under ICW-036 and ICW-084. Do not add a package or SDK policy without an agreed baseline.
**Related artifacts:** ICW-036 and ICW-084.
**Finding sources:** S1, S5, S14.

### F-013 Source-text test coupling

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Defer  
**Verification:** Partially confirmed  
**Severity:** P2  
**Confidence:** 80%. The source-text reads exist, but the claimed impact on agent reliability was not measured.
**Origin:** A-05, S1.

The audit found source-text tests in nine files and 24 reads at the fixed point. Some tests can couple refactors to source layout. The review does not establish that they pass when behavior fails.

**Rationale:** The source-text test search and existing ICW-022 scope support gradual extraction and behavior tests.
**Counter-evidence and deduplication:** No test conversion was required for this audit. ICW-022 already owns MainWindow extraction and testable seams.
**Recommendation and validation:** Defer broad replacement. Replace each source-text assertion when its behavior-level seam lands.
**Related artifacts:** ICW-022.
**Finding sources:** S1, S10, S12.

### F-014 Delay-based race tests

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Partially confirmed  
**Severity:** P2  
**Confidence:** 85%. Delay-based tests exist, but the need and design for deterministic seams depend on each race contract.
**Origin:** A-06, S1.

The audit counts 26 delay or sleep sites. Existing coordinator and coalescer tasks now require deterministic tests for their specific interleavings. The count alone does not establish that every delay is defective.

**Rationale:** [Coordinator tests](../../tests/InfiniteCanvas.Tests/TileWorkCoordinatorTests.cs) and [coalescer tests](../../tests/InfiniteCanvas.Tests/CoalescingAsyncActionTests.cs) are existing evidence surfaces. ICW-369 through ICW-373 own the distinct race contracts.
**Counter-evidence and deduplication:** The source review did not reproduce a failure. The task actions are already tracked by mechanism, so no umbrella task is needed.
**Recommendation and validation:** Keep focused deterministic interleaving criteria in the existing tasks.
**Related artifacts:** ICW-369, ICW-370, ICW-371, ICW-372, and ICW-373.
**Finding sources:** S1, S8, S9, S10, S11.

### F-015 Benchmark execution in CI

**Axis:** Standards  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P3  
**Confidence:** 99%. The fixed-point workflow builds benchmarks without running them.
**Origin:** A-07, S1.

CI compiles the benchmark project but does not run a timing gate. ICW-347 owns runtime-matched annotation evidence. No stable CI timing threshold exists.

**Rationale:** The [benchmark build step](../../.github/workflows/ci.yml#L39) only builds. [ICW-347](../tasks/active-tasks.md#L33) records the open matched Release capture.
**Counter-evidence and deduplication:** Local aggregate timings do not establish WPF runtime performance or a stable CI threshold.
**Recommendation and validation:** Keep runtime evidence under ICW-347. Do not add a noisy timing gate without a baseline.
**Related artifacts:** ICW-347 and ICW-064.
**Finding sources:** S1, S5, S12.

### F-016 Semantic task validation

**Axis:** Standards  
**Provenance:** Extension  
**Task disposition:** Update  
**Verification:** Partially confirmed  
**Severity:** P2  
**Confidence:** 99%. The validator catches schema and duplicate identity errors, but it does not prove task status matches completion evidence.
**Origin:** A-08, S1.

The audit correctly identifies gaps in semantic consistency checks. Its wording that the validator checks only schema is too broad. The current validator also rejects duplicate frontmatter keys and duplicate task identities.

**Rationale:** [Validate-TaskTracker.ps1](../../scripts/Validate-TaskTracker.ps1) validates parser and identity rules. ICW-081 owns the remaining status, evidence, and tracker-parity gaps.
**Counter-evidence and deduplication:** Schema validation already catches important structural errors. No second validator task is needed.
**Recommendation and validation:** Update ICW-081 to define a small semantic validation scope, then add tests for each adopted rule.
**Related artifacts:** ICW-081 and ICW-084.
**Finding sources:** S1, S11, S13.

### F-017 Corpus context cost

**Axis:** Standards  
**Provenance:** Correction  
**Task disposition:** Defer  
**Verification:** Partially confirmed  
**Severity:** P3  
**Confidence:** 95%. The audit's inventory counts do not match the fixed point, and context cost has no measurement.
**Origin:** A-09, S1.

The audit reports 252 tickets and 132 audit files. The pinned inventory has 259 tickets and 128 audit files. The pinned board has 242 lines, 1,475 `MainWindow.xaml.cs` lines, and 62 handoffs. The claimed agent context cost remains unmeasured.

**Rationale:** ICW-081 records the pinned inventory counts and separates them from untracked audit inputs.
**Counter-evidence and deduplication:** File counts do not quantify context cost or prove that a new summary index improves task success.
**Recommendation and validation:** Defer bulk rewriting. Measure retrieval cost before creating new documentation infrastructure.
**Related artifacts:** [ICW-081](../tasks/tickets/ICW-081-audit-ticket-corpus-reconciliation.md).
**Finding sources:** S1, S11.

### F-018 Viewport area and fit model

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P1  
**Confidence:** 95%. The target-consumer contract names the missing area and fit concepts, while current fit helpers remain in the host.
**Origin:** MVP-01, S1.

The reusable control does not expose the full visible, navigable, inspection, target, and focus area model or fit state. The requirements already record these behaviors under ICW-337.

**Rationale:** The [requirements contract](../requirements/functional-requirements-and-invariants.md#L67) lists the required behavior. [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs#L134) exposes the current viewport, while [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L1151) owns fit operations.
**Counter-evidence and deduplication:** A generic `ViewportChanged` event exists. It does not provide the full target-consumer contract.
**Recommendation and validation:** Keep this gap under ICW-337. Obtain first-host approval before implementing the area model.
**Related artifacts:** ICW-337.
**Finding sources:** S1, S3, S6, S7, S16.

### F-019 Bounded interaction options

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 95%. The control has interaction behavior, but it lacks a host-selected bounded options contract.
**Origin:** MVP-02, S1.

The control implements pan, zoom, region selection, and keyboard behavior. It does not expose the bounded host options named by the requirement. ICW-313 already limits future work to a small immutable options model.

**Rationale:** The [requirements contract](../requirements/functional-requirements-and-invariants.md#L74) and [CanvasControl](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L370) show the target and current boundary.
**Counter-evidence and deduplication:** Existing behavior works for the current host. The audit does not justify a general input-handler or plugin framework.
**Recommendation and validation:** Keep the scoped options work under ICW-313 and ICW-337. Validate only after the first host approves the option set.
**Related artifacts:** ICW-313 and ICW-337.
**Finding sources:** S1, S3, S10, S12, S16.

### F-020 Shared frame context

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 96%. The frame carries identity and viewport data, but the required conversion, scale, calibration, and unit context is absent.
**Origin:** MVP-03, S1.

`CanvasFrame` contains raster, items, viewport, dimensions, and identity. It does not carry the full shared coordinate conversion, device scale, calibration, and unit context. Existing requirements assign this work to ICW-337 and ICW-339.

**Rationale:** The [frame properties](../../src/InfiniteCanvas.Controls/CanvasFrame.cs#L91) and [requirements contract](../requirements/functional-requirements-and-invariants.md#L75) show the present and target contracts.
**Counter-evidence and deduplication:** The source uses separate conversion paths. A new frame-context type remains gated on a host-approved consumer matrix.
**Recommendation and validation:** Keep the requirement under ICW-337 and ICW-339. Prove matching transforms for raster, overlays, hit testing, and readout.
**Related artifacts:** ICW-337, ICW-339.
**Finding sources:** S1, S3, S6, S10, S16.

### F-021 Mapping and feature layers

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 93%. The requirements name display mapping, rulers, and plots, while the current plan lacks those layers.
**Origin:** MVP-04, S1.

The accepted contract includes display mapping or threshold, rulers, and a plot or profile surface. The current plan contains raster and existing overlay layers but does not define all these features. Existing tickets own the work.

**Rationale:** The [requirements](../requirements/functional-requirements-and-invariants.md#L76) and [CanvasFrame layer properties](../../src/InfiniteCanvas.Controls/CanvasFrame.cs#L115) define the gap.
**Counter-evidence and deduplication:** Richer layers remain gated on a first host. Do not introduce a generalized layer framework or duplicate ICW-337 work.
**Recommendation and validation:** Keep approved mapping and layer decisions under ICW-337, ICW-340, and ICW-343.
**Related artifacts:** ICW-337, ICW-340, ICW-343.
**Finding sources:** S1, S3, S6, S7, S16.

### F-022 Region notification request

**Axis:** Spec  
**Provenance:** Correction  
**Task disposition:** Reject  
**Verification:** Partially confirmed  
**Severity:** P2  
**Confidence:** 99%. `SelectedRegion` exists, no region-change event exists, and the requirement does not require that event.
**Origin:** MVP-05, S1.

Region selection and editing exist through `SelectedRegion`. The control has no dedicated region-change event. The requirement asks for region selection, not notification semantics. Do not create a task until a host requires that contract.

**Rationale:** [CanvasControl.Region.cs](../../src/InfiniteCanvas.Controls/CanvasControl.Region.cs#L10) exposes `SelectedRegion`. [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs#L218) exposes selection events, and [CanvasControlConsumerHostTests.cs](../../tests/InfiniteCanvas.Windows.Tests/CanvasControlConsumerHostTests.cs#L697) covers region behavior.
**Counter-evidence and deduplication:** The audit read only part of the source. The viewport council reviewed the complete region partial and test references.
**Recommendation and validation:** Reject the event request as a requirement gap. Add host-specific acceptance criteria if the need changes.
**Related artifacts:** ICW-334 and ICW-337.
**Finding sources:** S1, S3, S10, S16.

### F-023 Sample-type isolation

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Confirmed  
**Severity:** P1  
**Confidence:** 96%. Active application composition still consumes sample-owned types, and ICW-343 records the remaining extraction work.
**Origin:** MVP-06, S1.

The neutral host test proves that the control can host neutral fixtures. It does not prove that active application composition has removed sample tile and annotation types.

**Rationale:** [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs#L22) composes sample-owned types. [ICW-343](../tasks/tickets/ICW-343-external-material-and-annotation-adapters.md) owns adapter and isolation evidence.
**Counter-evidence and deduplication:** Existing boundary tests cover the control assembly. They do not prove full application composition isolation.
**Recommendation and validation:** Keep the work under ICW-343. Add an external fixture that proves heterogeneous annotations and source-session separation.
**Related artifacts:** ICW-337, ICW-343, ICW-349.
**Finding sources:** S1, S3, S7, S12, S16.

### F-024 Runtime annotation evidence

**Axis:** Spec  
**Provenance:** Corroboration  
**Task disposition:** Keep  
**Verification:** Partially confirmed  
**Severity:** P1  
**Confidence:** 99%. Aggregate benchmark figures exist, but the required matched WPF Release capture remains open.
**Origin:** MVP-07, S1.

The aggregate benchmark reports timing for 100,000 and 1,000,000 boxes. It does not measure the full WPF frame path. ICW-347 still requires a matched Release capture.

**Rationale:** [ICW-347](../tasks/active-tasks.md#L33) records the benchmark figures and open runtime gate. The audit's runtime limitation matches the existing task.
**Counter-evidence and deduplication:** The microbenchmark does not prove application frame rate. No separate performance task is required.
**Recommendation and validation:** Keep the gate under ICW-347. Compare matched runtime diagnostics at the required scene sizes.
**Related artifacts:** ICW-337 and ICW-347.
**Finding sources:** S1, S12, S16.

## Assumptions

| ID | Assumption | Effect if false | Evidence needed | Owner |
| --- | --- | --- | --- | --- |
| A-1 | CI requires the native FastNoise runtime asset at the declared project path. | ICW-129 may choose a different artifact contract. | A clean-checkout build with the selected asset source. | ICW-129 |
| A-2 | A later successful live tick can reconcile the retained pending rows and queued defects. | ICW-368 priority or commit semantics may change. | Deterministic interruption and recovery test. | ICW-368 |
| A-3 | The first external host needs the entire target-consumer viewport matrix. | ICW-337 can defer unsupported features. | Host-approved matrix. | ICW-337 |
| A-4 | Matched Release runtime evidence remains the annotation acceptance gate. | ICW-347 can revise its criteria. | Maintainer decision or accepted runtime capture. | ICW-347 |

## Open Questions

| ID | Question | Why it matters | Cheapest resolution | Owner |
| --- | --- | --- | --- | --- |
| Q-1 | Which pinned DLL source supplies `FastNoise.dll`? | The project path is absent, and the candidate test DLL has no compatibility proof. | Prove ABI and runtime compatibility, then run clean CI. | ICW-129 |
| Q-2 | Does live append use atomic batches or consistent per-row publication? | The test contract depends on this decision. | Add a failure-injection test after one row. | ICW-368 |
| Q-3 | Which requirements does the first viewport host approve? | This determines the reusable viewport contract. | Approve the ICW-337 host matrix. | ICW-337 |
| Q-4 | Which stale task rows require status changes? | Several rows contain completion evidence and conflicting next steps. | Compare each ticket, evidence, and both trackers under ICW-081. | ICW-081 |
| Q-5 | Does the task-hygiene council seat have a complete result? | The recovery workspace lacks its result file. | Recover the original result or retain this limitation. | Audit owner |

## Requests

| Priority | Request | Rationale | Required response |
| --- | --- | --- | --- |
| P1 | Select and verify the FastNoise DLL source. | The clean-checkout dependency remains unresolved. | Provide a compatible pinned artifact and a passing remote CI run. |
| P1 | Approve the first-consumer viewport matrix. | Feature work remains gated on host needs. | Approve or defer each ICW-337 matrix item. |
| P2 | Define live-append interruption semantics. | The current behavior has no behavior-level test. | Select atomic batch or consistent per-row publication. |

## Source Ledger

| ID | Source | Type | Revision or date | Read directly | Use and limitation |
| --- | --- | --- | --- | --- | --- |
| S1 | [User-supplied viewport audit](<./InfiniteCanvasWPF viewport MVP and agentic-readiness audit.md>) | Audit | Untracked input, 2026-12-02 | yes | Claim source only. Its statements do not prove their own conclusions. |
| S2 | Commit `9737722772af04f98a03ddc7107b68e6f81e9f95` | Git commit | 2026-12-02 | yes | Fixed point. The audit input itself is not part of this tree. |
| S3 | [Functional requirements](../requirements/functional-requirements-and-invariants.md) | Requirement | Fixed point | yes | Defines the first-consumer viewport contract. |
| S4 | Rendering, App, and Core test project files | Project | Fixed point | yes | Shows the expected FastNoise DLL path and conditional platform define. |
| S5 | [CI workflow](../../.github/workflows/ci.yml) | Workflow | Fixed point and updated worktree | yes | Fixed-point claims and post-change workflow structure. |
| S6 | [CanvasFrame.cs](../../src/InfiniteCanvas.Controls/CanvasFrame.cs), [CanvasControl.xaml.cs](../../src/InfiniteCanvas.Controls/CanvasControl.xaml.cs), [CanvasControl.Region.cs](../../src/InfiniteCanvas.Controls/CanvasControl.Region.cs) | Code | Fixed point | yes | Frame, viewport, selection, and region behavior. |
| S7 | [MainWindow.xaml.cs](../../src/InfiniteCanvas.App/MainWindow.xaml.cs) | Code | Fixed point | yes | Live append, host fit behavior, frame copy, and sample composition. |
| S8 | [TileWorkCoordinator.cs](../../src/InfiniteCanvas.Rendering/TileWorkCoordinator.cs) | Code | Fixed point | yes | Disposal ordering. |
| S9 | [CoalescingAsyncAction.cs](../../src/InfiniteCanvas.Core/CoalescingAsyncAction.cs) | Code | Fixed point | yes | Worker request and retirement ordering. |
| S10 | Coordinator, coalescer, region, and consumer-host tests | Tests | Fixed point | yes | Existing coverage reviewed. No tests ran at the fixed point. |
| S11 | [active-tasks.md](../tasks/active-tasks.md) and [task-tracker.md](../tasks/task-tracker.md) | Tracker | Updated worktree | yes | Current task ownership, status corrections, and validation notes. |
| S12 | ICW-022, ICW-129, ICW-313, ICW-337, ICW-343, ICW-347, and ICW-363 tickets | Tasks | Fixed point and updated worktree | yes | Existing ownership and acceptance criteria. |
| S13 | [Validate-TaskTracker.ps1](../../scripts/Validate-TaskTracker.ps1) | Validator | Current worktree | yes | Schema and identity checks. It does not prove semantic completion. |
| S14 | [Directory.Build.props](../../Directory.Build.props) and installed .NET SDK target generation | Build configuration | Fixed point and local SDK | yes | Disproves the audit's broad analyzer claim and confirms target-generated Windows symbols. |
| S15 | `D:\Temp\Subagents\audit-synthesis-2026-12-02-2221\seat-ci\result.md` | Council result | 2026-12-02 | yes | Independently reviewed workflow and FastNoise artifact claims. |
| S16 | `D:\Temp\Subagents\audit-synthesis-2026-12-02-2221\seat-viewport\result.md` | Council result | 2026-12-02 | yes | Independently reviewed all MVP claims, including region behavior. |
| S17 | `D:\Temp\Subagents\audit-synthesis-2026-12-02-2221\seat-task-hygiene\prompt.md` and session summary | Council artifact | 2026-12-02 | partial | The prompt exists. A complete result file is absent. |
| S18 | `D:\Temp\Subagents\audit-synthesis-2026-12-02-2221\validation-output.txt` | Validation | 2026-12-02 | yes | Records task validation, workflow parsing, and whitespace checks for the current worktree, not a clean remote CI run. |

## Task and Sprint Updates

| Finding | Task action | Tracker locations | Sprint impact |
| --- | --- | --- | --- |
| F-001 | Keep native DLL provisioning under ICW-129. Do not use the test DLL before compatibility proof. | ICW-129, both task trackers | Clean-checkout CI remains blocked on a verified asset source. |
| F-002 | Keep current frame handoff reconciliation under ICW-375. | ICW-375, ICW-318 | No performance choice without matched Release evidence. |
| F-003-F-005 | Keep distinct coordinator and live-append work under ICW-369, ICW-372, and ICW-368. | Tickets and both task trackers | ICW-368 remains P3 pending behavior evidence. |
| F-006 | Close the redundant platform-define cleanup under ICW-378. | ICW-378, both task trackers | Debug, Release, and focused Windows tests pass. |
| F-007-F-008 | Keep ICW-363 Done, remove the stale duplicate ICW-028 row, and extend corpus reconciliation under ICW-081. | ICW-363, ICW-081, both task trackers | Remaining status and owner conflicts stay open. |
| F-009-F-010 | Close the fast CI feedback work under ICW-377. | ICW-377, both task trackers | Await a remote workflow run. |
| F-011-F-017 | Defer broad coverage, toolchain, test migration, benchmark gate, and corpus-size actions. | ICW-022, ICW-036, ICW-081, ICW-084, ICW-347 | No speculative infrastructure added. |
| F-018-F-024 | Keep existing viewport and performance work under ICW-313, ICW-337, ICW-339, ICW-340, ICW-343, and ICW-347. Reject a region event without a host requirement. | Existing tickets and requirements | No duplicate viewport task created. |

## Validation

- `dotnet build src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj --configuration Debug --no-restore` passed with zero warnings and errors.
- `dotnet build src/InfiniteCanvas.Rendering/InfiniteCanvas.Rendering.csproj --configuration Release --no-restore` passed with zero warnings and errors.
- `dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --no-restore --filter FullyQualifiedName~ZeroCopyBitmapFactoryTests` passed 23/23.
- The full Windows test suite passed 59/59 with the new hang flags.
- The full Core test suite passed 247/247 with `TEMP` and `TMP` on D.
- Workflow YAML parsing and structural checks passed.
- `pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks` passes 264 task files and skips 5 legacy markdown files.
- `git diff --check` passes. Git emits a line-ending warning for the unrelated working-copy change to `README.md`.
- No GitHub Actions run verified clean-checkout FastNoise provisioning.
