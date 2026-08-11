# InfiniteCanvasWPF — Audit Delta #9: Streamlining & Legacy Cleanup

**Scope of this pass:** Re-cloned to `origin/main` (`63e8c43`, 20 new commits since the last audit — Waves K/L/M-ish work: retained-mode annotation overlays, anisotropic mip selection, a source-neutral tile materializer rename, and a dormant-abstraction cleanup pass). Per this session's specific ask, this pass prioritized **simplification opportunities** — dead code, duplicated structures, legacy leftovers safe to remove — over new bug-hunting, though the headline item below is both.

---

## Confirmed resolved since last pass (brief, not re-detailed)
- **`ICW-329`-adjacent anisotropic mip fix**: `SelectMipLevel` now computes `horizontalLod`/`verticalLod` independently from `ScaleX`/`ScaleY` rather than collapsing to `Math.Min` — closes `BUG-017` from the requirements audit.
- **Defect-sampling alignment** (`73c22b5`): the pixelometer/renderer defect-precedence mismatch I traced in Delta #2 now has a real contract (`ICW-035`), a shared code path in `MainWindow.xaml.cs`, and dedicated tests in `ZeroCopyBitmapFactoryTests.cs`.

---

## Headline Finding — The Wave H "physical assembly extraction" was never actually completed: the old `CanvasControl`/`CanvasFrame` files are still sitting in `InfiniteCanvas.App`, fully compiled, and have already diverged from the real ones — **High confidence, safe and verified to delete**

`ICW-316` ("Physical assembly extraction — `CanvasControl` and `CanvasFrame` move into the new `InfiniteCanvas.Controls` WPF library") is marked **Done**, delivered as Wave H, with stated acceptance evidence including *"library builds with no App/Rendering/Spatial references (boundary test added)."* That test verifies the **new** `InfiniteCanvas.Controls` project doesn't reach back into `App`/`Rendering`/`Spatial` — it says nothing about whether the **old** copies were actually deleted from `InfiniteCanvas.App`. They weren't:

```
src/InfiniteCanvas.App/Controls/CanvasControl.xaml       (560 lines, .xaml.cs)
src/InfiniteCanvas.App/Controls/CanvasFrame.cs
src/InfiniteCanvas.Controls/CanvasControl.xaml           (698 lines, .xaml.cs)   <- the real one
src/InfiniteCanvas.Controls/CanvasFrame.cs
```

Both pairs are full, independent implementations — not stubs, not `[Obsolete]`-marked forwarders. Checked whether the old copy is actually still built: `InfiniteCanvas.App.csproj` has no `<Compile Remove>` for the `Controls/` folder and SDK-style projects glob all `.cs`/`.xaml` files by default, so `InfiniteCanvas.App.Controls.CanvasControl` and `.CanvasFrame` **are compiled into the app binary today**, alongside the real `InfiniteCanvas.Controls.CanvasControl` that `MainWindow.xaml` actually instantiates (`xmlns:controls="clr-namespace:InfiniteCanvas.Controls;assembly=InfiniteCanvas.Controls"`, line 72: `<controls:CanvasControl .../>`). The `appcontrols:` XML namespace alias in `MainWindow.xaml` (pointing at `InfiniteCanvas.App.Controls`) is real and still used — but only for `SliderTextBox`/`TileBackgroundSettingsView`/`TileBackgroundNoiseSettingsView`, never for `CanvasControl` or `CanvasFrame`. Confirmed via `grep` across `src/` and `tests/`: zero references to `InfiniteCanvas.App.Controls.CanvasControl` or `.CanvasFrame` anywhere outside their own declaration files. Nothing breaks if they're deleted.

**They've also already drifted**, which is the part worth flagging loudest: diffing the two `CanvasFrame.cs` files shows the old one is missing everything that's landed since the copy was made — `CanvasFrameIdentity`, `CanvasLayerPlan`, the frozen-raster validation guard, the `Array.AsReadOnly` defensive copy on `Items`, and the `Revision`/`Identity` consistency check that closed `ICW-328` (which I flagged as dead groundwork in Delta #8 and confirmed wired in Delta #... this session). If anyone — human or another audit agent — greps for `CanvasControl.xaml.cs`, gets two hits, and edits the wrong one (an easy mistake given `ICW-022`, still `In Progress`, and several other ticket file-lists still literally cite the old path), the fix would silently do nothing, because the file being edited isn't the one WPF actually loads.

**Recommendation:** Delete both old files (`src/InfiniteCanvas.App/Controls/CanvasControl.xaml[.cs]`, `src/InfiniteCanvas.App/Controls/CanvasFrame.cs`) and grep-fix the stale path references in `ICW-022`'s ticket file so it points at the real location. This is a pure subtraction — no behavior changes, no test changes needed (none reference the old path), and it removes a live foot-gun for every future contributor to this codebase.

---

## Second Finding — A fully dead, self-referential pair of speculative abstraction types: `IRenderer<TScene, TOutput>` and `ViewportRenderRequest`

```csharp
// IRenderer.cs — entire file
public interface IRenderer<in TScene, out TOutput>
{
    TOutput Render(TScene scene, ViewportRenderRequest request);
}
```

`grep -rln "IRenderer"` across `src/` and `tests/` returns exactly one file: its own declaration. `ViewportRenderRequest` — the type this interface's only method signature depends on — has the identical property: zero references anywhere outside `IRenderer.cs` and its own file. Neither type is implemented, constructed, or consumed anywhere in the codebase. `ZeroCopyBitmapFactory` (the actual renderer) uses a concrete, non-generic API and doesn't know either type exists.

This looks like early scaffolding for a pluggable-renderer abstraction that was never adopted — worth calling out now specifically because a cleanup pass just landed (`ea05995`, "remove dormant rendering abstractions") and missed this pair, meaning it's either a genuine oversight in that pass or these two postdate it. Either way, they meet the same bar that pass was already applying elsewhere.

**Recommendation:** Delete `IRenderer.cs` and `ViewportRenderRequest.cs`. If a pluggable-renderer abstraction is wanted later, it should be designed against the real `ZeroCopyBitmapFactory` call shape at the time it's actually needed, rather than kept on ice against a shape that's already stale.

---

*This delta report should be read alongside `icw-wave-e-audit.md`, `icw-wave-e-audit-delta-2.md` through `-8.md`, and `icw-viewport-requirements-audit.md`. It does not repeat their content.*
