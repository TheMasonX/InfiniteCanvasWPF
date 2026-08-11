# ICW-349 Annotation Visual Ownership Handoff

## Status

The annotation visual ownership slice is complete after the council review fixes.

## Scope

- Add the neutral `ICanvasItemVisual` and `ICanvasItemVisualProvider` contracts.
- Inject the visual provider through `ICanvasProviderSet`.
- Move retained annotation elements, labels, tooltips, brush caches, pooling, and selection animation into `CanvasControl`.
- Keep sample annotation conversion and display settings in the rendering provider.
- Remove annotation WPF ownership from `MainWindow.xaml.cs`.
- Add a consumer-host test for a non-sample item.
- Add provider revision invalidation and hidden-layer regression coverage.

## Evidence

- Core tests pass, 229 of 229.
- Windows tests pass, 44 of 44.
- Focused consumer-host tests pass, 18 of 18.
- Task tracker validation passes.
- `git diff --check` passes.
- The application Release build passed before the final test-only edits. A later build was blocked by running application and Visual Studio processes that locked output assemblies.

## Findings

`CanvasControl` owns the retained annotation visual lifecycle without sample type casts. The sample provider supplies labels, colors, tooltip content, and display options through Core contracts.

## Council Outcome

The council accepted the scoped slice after four fixes. It deferred the Controls to
ViewModels dependency decision, aggregate high-count control rendering, heterogeneous
external adapters, and runtime lifecycle evidence.

## Next Step

Run full validation, then extract tile geometry and grid composition. Keep the deferred
external-host work under ICW-337, ICW-341, and ICW-343.
