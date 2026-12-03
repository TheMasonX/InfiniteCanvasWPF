# InfiniteCanvasWPF

A WPF inspection canvas for large monochrome image tiles and spatially indexed defect annotations.
The sample scene generates a configurable grid of deterministic `8192x2048` Gray8 images with separate
grayscale bitmap defects, class-colored bounding boxes, selectable class-or-ID labels, metadata tooltips,
tile-grid overlay, and animated selection outlines.

Architecture baseline for a high-scale infinite canvas engine targeting .NET 10 and WPF.

## Solution layout

- `src/InfiniteCanvas.App` - runnable WPF MVP with live data, pan, zoom, and resize handling
- `src/InfiniteCanvas.Controls` - reusable WPF viewport, frame publication, and annotation visuals
- `src/InfiniteCanvas.Core` - spatial primitives and shared contracts
- `src/InfiniteCanvas.Rendering` - renderer abstractions and the Windows zero-copy bitmap surface
- `src/InfiniteCanvas.Spatial` - pluggable spatial index contracts plus immutable/live hybrid implementations
- `src/InfiniteCanvas.ViewModels` - MVVM-friendly view models using CommunityToolkit.Mvvm
- `tests/InfiniteCanvas.Tests` - focused NUnit coverage for live updates and snapshot publication
- `tests/InfiniteCanvas.Windows.Tests` - Windows-only WPF interop and bitmap lifetime coverage
- `benchmarks/InfiniteCanvas.Benchmarks` - BenchmarkDotNet suites for spatial queries, rebuilds, and frame generation

## Host the inspection control

Reference `InfiniteCanvas.Controls` in your WPF project. Bind the scene and optional
display providers from your host view model:

```xml
<ic:CanvasControl xmlns:ic="clr-namespace:InfiniteCanvas.Controls;assembly=InfiniteCanvas.Controls"
                  x:Name="Surface" SceneSource="{Binding Scene}" ProviderSet="{Binding Providers}" />
```

Implement `ICanvasSceneSource` for world bounds, spatial queries, and resident pixel
reads. Implement `ICanvasItemVisualProvider` to customize defect colors, labels,
tooltips, and priority. Increment its revision when display options change.
Use `SelectionChanged` to populate your defect inspector.

Set scene bounds when loading the material. On viewport or scene changes, render a
frozen bitmap and capture its world viewport, visible items, and scene identity for
the same request. Publish on the UI thread with an increasing render sequence:

```csharp
Surface.PublishFrame(new CanvasFrame(bitmap, visibleItems, viewport, totalItemCount, identity));
Surface.SetLoadingState(null, visible: false);
```

See [the external host test](tests/InfiniteCanvas.Windows.Tests/ExternalViewportHostTests.cs)
for a tile source and a complete frame-to-selection example.

### Render recorded or live inspection imagery

Reference `InfiniteCanvas.Rendering` for the Windows rasterizer. Give each
`BackgroundTileDescriptor` a source ID, tile ID, content revision, world bounds,
and native pixel dimensions. World bounds may be in millimetres and can have
a nonzero origin and different horizontal and vertical pixel pitches.

For one encoded image per tile, the host supplies a stream opener. For example,
`files` below maps source-qualified tile revisions to recorded TIFF paths.

```csharp
var source = new EncodedImageTileSource((tile, cancellation) =>
{
    cancellation.ThrowIfCancellationRequested();
    return ValueTask.FromResult<Stream>(
        File.OpenRead(files[(tile.SourceId, tile.TileId, tile.ContentRevision)]));
});
```

The adapter disposes each stream, decodes its first image, and supplies the
requested Gray8 display mip. Its optional WPF `Rotation` argument handles
quarter-turn camera mounting. Specify native dimensions after rotation. Keep
original measurement values in the scene source when displaying higher-bit-depth
imagery. An acquisition SDK or an existing pyramid can implement
`IBackgroundTileSource` directly and return its own canonical mip bytes.

Pass the source to the existing `BackgroundTileMaterializer`. For each visible
descriptor, request `BackgroundTileMipPolicy.SelectMipLevel(camera, descriptor)`.
Queue a refresh on completion and gather the best resident payloads by their
actual cache keys. Render on a worker and publish the resulting frozen image on
the UI dispatcher with a frame identity captured for the same request:

```csharp
var bitmap = renderer.RenderMaterialSnapshot(visibleTiles, camera, residentPayloads);
```

Here `renderer` is a `ZeroCopyBitmapFactory` sized to the output viewport. The
snapshot owns its pixels and survives resizing, reuse, and disposal of the
factory. Overlapping tiles draw in priority, tile ID, then source ID order.
Missing tiles use their descriptor's placeholder. Give each new acquisition a
distinct scene session ID so late frames cannot replace its imagery or selection.

### Two webmaps and a detail viewer

The demo opens with two viewports showing two generated views. Use the **Views**
controls to change the number of available data sources. **Add viewport** and
**Remove last** change the number of map panes. The dropdown above each map
chooses its source. Multiple maps can inspect the same view at different zoom
levels, and a view can exist without a map. Removing a view switches its maps
to View 1. Display settings are shared in the demo.

Click a defect or use the arrow keys in a map to show that same object and
its surrounding material in the sidebar defect viewer. Changing the selected
map's source or removing that map clears the viewer.

Every map draws the physical web's slit and edge reports with its own camera.
The **Demo simulation** section controls the number of available feeds, material
speed, tile layout and texture, defects per tile, slit count, edge positions and
wander. Regenerate the scene to apply geometry and generator edits. Material
speed applies immediately. The live refresh interval is a display setting.

The demo settings file has separate `Display` and `DemoSimulation` sections.
Consumers can use `CanvasDisplaySettings` with their own data source. Simulation
width is in pixels and must divide evenly across the tile columns. Edge positions
and wander are fractions of that width in JSON and percentages in the UI.
Existing flat settings are read and migrated on the next save.

Place ordinary `CanvasControl` instances in a WPF grid sized for the workstation.
Give the top and bottom maps distinct sources and provider sets. Give a detail
pane the source for the selected side. Each pane has its own camera, visible
tile query, mip request, and overlays. Set `ReadoutVisibility="Collapsed"` on
small panes when the readout would cover the defect.

After layout and scene initialization, link the maps in world coordinates.
Both sides must use the same downweb origin, direction, and units. Horizontal
zoom and overlay choices stay independent. Dispose the link on removal.

```csharp
var mapLink = new VerticalViewportLink(topMap, bottomMap);
```

Handle either map's selection to update a detail pane. The host owns the choice
of which pane to update, so a second viewer can stay pinned for comparison.
Initialize the detail pane's scene bounds before framing the item.

```csharp
void ShowSelectedDefect(CanvasControl map, CanvasControl detail)
{
    detail.SceneSource = map.SceneSource;
    detail.ProviderSet = map.ProviderSet;
    if (map.SceneSource is { } source) detail.SetSceneBounds(source.SceneBounds);
    detail.SetSelection(map.SelectedItem);
    if (map.SelectedItem is { } defect) detail.ShowWorldRegion(defect.Bounds);
}
```

Subscribe each pane's renderer to its own viewport and size changes. Share
source-qualified resident data when appropriate and request mips using that
pane's camera. A close-up can request native pixels while a narrow webmap uses
a reduced mip. Matching station IDs on opposing surfaces need distinct source IDs.

With one shared cache and coordinator, create one `ViewportInterestRegistry`
and call `Register()` per pane on the host UI thread. For each render, call
`registration.Publish(interest)` before requesting tiles, passing the registration
as the materializer claimant. Publish `ViewportInterestSet.Empty` for a hidden
pane, and dispose its registration when closed. The registry publishes the union
of demand and pins; one pane can release a tile while another still uses it.
Use the registry as the sole publisher of interest and pins for those services.

To drive detail from a drawn region instead, handle `map.RegionChanged` and
pass the committed `e.Region` to `detail.ShowWorldRegion` when present.
Preview drags do not trigger detail renders.

The Windows tests `TwoMaterialMapsLinkOnlyDownwebAndFocusAnIndependentDetailView`
and `MapAndDetailChooseIndependentMipsFromSharedResidentData` exercise the layout,
navigation and actual raster values without a mouse or a screenshot.

### Add inspection overlays

Place any WPF element in `BackgroundOverlay` (above the raster, below annotations)
or `ForegroundOverlay` (above annotations). Stack multiple layers inside a WPF
`Grid` and use `Panel.ZIndex` to order its children. For example:

```xml
<ic:CanvasControl.ForegroundOverlay>
    <Grid>
        <Image Source="{Binding SegmentationMask}" Opacity="0.4" Stretch="Fill" IsHitTestVisible="False" />
        <ItemsControl ItemsSource="{Binding Measurements}" />
    </Grid>
</ic:CanvasControl.ForegroundOverlay>
```

Update viewport-dependent overlays in `FramePublished`. Use `frame.WorldToRaster(x, y)`
for overlay positions and `frame.RasterToWorld(x, y)` for their inverse. These
methods use the accepted frame's pixel dimensions and world bounds. Use ordinary WPF input handlers for interactive
elements. Set `IsHitTestVisible="False"` for decoration that should pass input
through. The control retains both overlays between frames and clips them to
the image. The demo tile grid uses this same public API.

### Follow a live inspection strip

Enable `FollowLiveEnd` on the control for a vertical feed. Publish the updated
scene bounds, items, and revision together in your scene source, then raise
`SceneChanged`. Acquisition threads may raise this event directly. The control
coalesces notifications on the WPF dispatcher, moves to the bottom edge, and
raises `ViewportChanged`. Use your normal frame renderer in that handler.
Disable follow to inspect a fixed position. In the demo, **Material speed (rows/s)** controls downweb travel
(default 0.25 tile rows per second). **Live interval (ms)** controls how often the
demo publishes that travel (100 to 5,000 ms, default 200). A real source can publish on arrival through the same event.

For a moire comparison, use **Blend minified native pixels** in the side panel.
Clear it to compare point sampling with adjacent native-pixel blending enabled.
The stripe regression test checks a one-eighth-pixel pan. Compare both modes
during anisotropic zoom and mip transitions. Moire predates the recent renderer
change. See [ICW-364](docs/tasks/tickets/ICW-364-moire-pattern-visual-regression.md).

Click the viewport to focus it. Down and Up cycle forward and backward through
defects by center Y, then X, then ordinal ID, wrapping at each end. Ctrl+drag
draws a world-space region. Ctrl+Shift+drag within nine screen units of a
corner moves that corner. Ctrl+click clears the region. While a region is
active, cycling includes only defects whose centers lie inside or on its edge.

## Run the MVP

Install the pinned FastNoise2 Windows native library before the first local build.
The installer checks the release archive and DLL SHA-256 hashes.
It refuses to overwrite a different DLL.

```powershell
pwsh -NoProfile -File scripts/Install-FastNoiseNative.ps1 -DestinationPath inc/FastNoise2/bin/FastNoise.dll
```

The demo starts with a deterministic 2-by-32 inspection scene containing 64 lazily generated
monochrome image tiles and indexed defect annotations. Use the side panel to regenerate the
scene, tune tile and defect generation, choose annotation display options, and inspect the
selected annotation's feature values. Drag with the left mouse button to pan, use the right
mouse button for anchored panning, and turn the wheel to zoom around the pointer. Once one axis fits, further wheel
zoom compresses only the other axis. Use Shift+wheel to scroll vertically, or drag
a scrollbar thumb to jump anywhere along the material.

```shell
dotnet run --project src/InfiniteCanvas.App/InfiniteCanvas.App.csproj
```

## Implemented design pillars

### Spatial indexing and live data

`ISpatialIndexService<T>` keeps consumers independent from the indexing algorithm. The supplied
`StrTreeSpatialIndexService<T>` uses NetTopologySuite's immutable packed STR-tree, while
`LinearSpatialIndexBuilder<T>` remains available as a simple fallback and testing implementation.

`LiveSpatialIndexService<T>` decorates any builder with the hybrid model used by the spatial
contracts and view-model tests:

- immutable published snapshot for stable reads
- hot buffer for incoming items
- one atomically published state containing the snapshot, publishing batch, and hot buffer
- non-blocking queries that merge those sources without losing or duplicating items
- asynchronous snapshot publication through a pluggable `ISpatialIndexBuilder<T>`

The shipped inspection scene builds its annotation index once per regeneration and uses the
same query contracts for viewport culling and selection. This keeps dynamic R-tree,
uniform-grid, directionally weighted binning, or GPU-backed implementations replaceable
without changing consumers.

### Projection

`CameraTransform` is UI-independent and uses atomic immutable state. It supports panning,
uniform or non-uniform zoom, configured scale limits, world-to-screen projection, and inverse
viewport calculation.

### Rendering

`InfiniteCanvas.Rendering` multi-targets `net10.0` and `net10.0-windows`. The Windows target
provides `ZeroCopyBitmapFactory`, which owns a Kernel32 file mapping, writes BGRA32 pixels
directly into unmanaged memory, and returns a frozen `InteropBitmap`. The factory must remain
alive while WPF uses its bitmap and must be disposed after the bitmap is removed from the
visual tree. The cross-platform target exposes the rendering contracts and validated buffer
layout so core logic and tests do not depend on WPF.

### MVVM

`CanvasViewportViewModel<T>` uses CommunityToolkit.Mvvm source generators. Its refresh
command is asynchronous, runs spatial queries away from the caller thread, exposes
`IsRunning` through `IAsyncRelayCommand`, and publishes only lightweight state changes.

## Validation

```shell
dotnet build InfiniteCanvasWPF.slnx --configuration Release
dotnet test tests/InfiniteCanvas.Tests/InfiniteCanvas.Tests.csproj --configuration Release
dotnet test tests/InfiniteCanvas.Windows.Tests/InfiniteCanvas.Windows.Tests.csproj --configuration Release
```

## Benchmarks

Build benchmarks in Release mode, then select the target and suite explicitly. The cross-platform
target includes STR-tree queries, live-buffer queries, and snapshot rebuilds. The Windows target
also includes world-to-screen projection and zero-copy bitmap generation.

```shell
dotnet build benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release
dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release --framework net10.0 --no-build -- --filter "*StrTreeQueryBenchmarks*"
dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release --framework net10.0-windows --no-build -- --filter "*ProjectionAndBitmapBenchmarks*"
dotnet run --project benchmarks/InfiniteCanvas.Benchmarks/InfiniteCanvas.Benchmarks.csproj --configuration Release --framework net10.0-windows --no-build -- --filter "*TileMaterializationBenchmarks*"
```

Use `--list flat` to list suites and `--job Dry` for a quick harness smoke test. A full run includes
10-million-record cases and can require substantial time and memory. Benchmark artifacts are ignored,
and benchmark timing is not enforced as a unit-test or CI pass/fail threshold.
