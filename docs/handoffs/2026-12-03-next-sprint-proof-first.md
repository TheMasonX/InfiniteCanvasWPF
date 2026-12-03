# Next Sprint Handoff, Proof First

Date 2026-12-03
Status Proposed
Duration One work week, planning assumption
Owner Not assigned

## Objective

Prove current user-facing paths and the source-to-raster boundary before new architecture work.

## Baseline

Review commit `d49c89ecda458b207f1da320dc5928f515e31ae6`.

CI run 47041959945 passes native provisioning, restore, solution build, Core tests, Windows tests, and benchmark build.
The quality gate fails because four lines in the external production-readiness audit contain trailing spaces.
The worktree removes those spaces. A new remote run remains required.

The focused `BackgroundTileMaterializerTests` suite passes 14/14.
The first external consumer and its matrix approver remain unknown.

## Worktree Constraints

The worktree contains user edits in `MainWindow.xaml.cs`, `SlitOverlay.cs`, task trackers, ICW-365, and audit records.
Keep those changes intact.
This plan adds task records and the CI whitespace correction.
Do not stage, commit, or push any change without owner approval.

## Sprint Lanes

### CI and noise continuity

Keep ICW-129 in progress.
Run the remote workflow after the whitespace correction reaches GitHub.
Require every quality and build job to pass.
Run the focused noise tests.
Prove horizontal and vertical tile boundaries against one wide world-space reference at mip zero and one reduced mip.
Run a freshly built application and record the viewport result.

### Viewport compositor proof

Add one Windows integration test under ICW-341.
Feed source-neutral materializer bytes into the production raster compositor.
Assert the expected output pixels.
Record fixture provenance and the evidence state.
Do not claim provider parity or production performance.

The narrow compositor test does not require approval of the full consumer matrix.
Approval remains a gate for new contracts, adapter expansion, and adoption claims.

### Manual acceptance

Run the ICW-365 check in the Windows app.
Confirm new slit reports appear at the live station.
Confirm earlier report positions remain fixed.

Run the ICW-379 check in the Windows app.
Confirm navigation pauses follow mode.
Confirm the idle timer resumes follow mode when enabled.
Confirm settings persist after restart.

No owner has these checks.

## Deferred Work

Defer ICW-364 until matched captures compare point sampling and blending under the same scene, camera path, zoom, and mip transitions.
Do not claim that blending improves moire.

Defer ICW-368 because no runtime test reproduces the failure.
Keep its deterministic interruption test as the next evidence gate.

Defer implementation of ICW-369 through ICW-376 until each audit finding has a deterministic reproduction.
The coordinator review recommends ICW-369 before ICW-370 and ICW-372 in a separate lane.
The council selects evidence gathering before implementation.
Wait for an owner decision on the frame handoff contract before starting ICW-375.
Define the callback diagnostic contract before starting ICW-376.

Keep ICW-343 adapter expansion behind the first-consumer matrix and its existing dependency gates.
ICW-343 now matches the In Progress status in both live trackers.
ICW-076 reset tests pass. Broader adapter and migration evidence remains open.

## Exit Criteria

- A new GitHub Actions run passes native provisioning, build, tests, benchmark build, task validation, and whitespace checks.
- ICW-129 records exact seam test results and a fresh-application result.
- ICW-341 proves materializer bytes reach the production compositor.
- ICW-365 and ICW-379 record their manual acceptance results or explicit blockers.
- The task validator and `git diff --check` pass.
- The plan preserves all user-owned worktree changes.

## Planning Validation

The task validator passes 264 task files and skips 5 legacy markdown files.
The focused `BackgroundTileMaterializerTests` suite passes 14/14.
`git diff --check` passes.
Git reports an existing line-ending notice for the ICW-365 ticket.

## Validation Commands

```text
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~SampleImageGeneratorTests
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release --filter FullyQualifiedName~BackgroundTileMaterializerTests
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release --filter FullyQualifiedName~ExternalViewportHostTests
pwsh -NoProfile -File scripts/Validate-TaskTracker.ps1 -Path docs/tasks
git diff --check
```

## Next Action

Confirm sprint owners and commit authorization.
Then run the lanes in sequence and update this handoff with actual results.

## Local sprint execution, 2026-12-03

Validated the working tree on d49c89e, including the pending live-slit changes. Release solution build passed with zero warnings and errors, including the benchmark project. Core passed 247/247 and Windows passed 60/60. The native provisioning script verified the pinned FastNoise DLL. The focused generator and materializer groups passed 53/53.

| Gate | Evidence |
| --- | --- |
| ICW-129 | Both continuous-field tests compare all four tiles in a 2-by-2 grid against the corresponding bytes of a single 64-by-32 world-space reference. Mip 0 and mip 1 matched across both axes. The freshly built WPF demo displayed textured material across the viewport and continued rendering at the growing end during live acquisition. |
| ICW-341 | MaterializedExternalGray8BytesReachProductionCompositor passed. A synthetic external provider produced an asymmetric 8-by-8 Gray8 ramp through BackgroundTileMaterializer. CopyPixels on the production compositor output matched all 64 expected BGRA pixels, including alpha. The sample pixel factory would throw if invoked. The compositor still requires SampleImageTile geometry and its cache-key convention. |
| ICW-365 | The desktop showed cyan slits stepping along the advancing strip. A running-window probe observed at least three new stations, three crossweb values per station, varying values between stations, and exact preservation of all 4,096 pre-existing station/value sets. |
| ICW-379 | In the desktop app, a viewport click paused follow, follow resumed after idle, and a mouse drag paused it again. Closing and reopening the executable restored enabled live, follow, and idle-resume controls. A separate running-window probe checked a 2-second timeout, confirmed follow stayed paused when disabled, and round-tripped all six settings through the host save path and JSON loader. |

The local task validator passed 264 task files and skipped five legacy files. The working-tree whitespace check passed. Remote CI for this working tree is outstanding under the no-push instruction. Consumer-owned imagery, reference viewport, acceptance matrix and approver are still needed for production parity. The synthetic compositor fixture and short desktop run do not establish resource bounds or competitive performance.
