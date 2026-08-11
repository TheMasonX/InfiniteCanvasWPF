# ICW-349 Annotation Visual Ownership Handoff

## Status

The annotation visual ownership slice is complete and pushed before council review.

## Scope

- Add the neutral `ICanvasItemVisual` and `ICanvasItemVisualProvider` contracts.
- Inject the visual provider through `ICanvasProviderSet`.
- Move retained annotation elements, labels, tooltips, brush caches, pooling, and selection animation into `CanvasControl`.
- Keep sample annotation conversion and display settings in the rendering provider.
- Remove annotation WPF ownership from `MainWindow.xaml.cs`.
- Add a consumer-host test for a non-sample item.

## Evidence

- Core tests pass, 229 of 229.
- Windows tests pass, 44 of 44.
- Focused consumer-host tests pass, 18 of 18.
- Task tracker validation passes.
- `git diff --check` passes.
- The application Release build passed before the final test-only edits. A later build was blocked by running application and Visual Studio processes that locked output assemblies.

## Findings

`CanvasControl` owns the retained annotation visual lifecycle without sample type casts. The sample provider supplies labels, colors, tooltip content, and display options through Core contracts.

## Next Step

Run a three-seat council review of the extraction. Apply accepted findings in a follow-up commit.
