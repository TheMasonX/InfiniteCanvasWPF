using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Windows.Tests;

[TestFixture]
[Apartment(ApartmentState.STA)]
public sealed class ExternalViewportHostTests
{
    [Test]
    public async Task MaterializedExternalGray8BytesReachProductionCompositor()
    {
        var tile = new BackgroundTileDescriptor("line-camera-A", "external-pattern", 73,
            new SpatialBounds(1250, 7000, 4, 2), 8, 8);
        var request = new BackgroundTileRequest(tile, 0);
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(new EncodedImageTileSource(OpenRecordedTile), coordinator, 1024);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Assert.That(materializer.Request(request, tile, CancellationToken.None, _ => ready.TrySetResult(),
            ex => ready.TrySetException(ex)), Is.True);
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.That(materializer.TryGetBestResident(request, out var payload), Is.True);

        using var compositor = new ZeroCopyBitmapFactory(8, 8);
        var image = compositor.RenderMaterialSnapshot([tile], new CameraSnapshot(2, 4, -2500, -28000),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload });
        compositor.RenderMaterialSnapshot([], new CameraTransform().Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>());
        compositor.Dispose();
        var frame = new CanvasFrame(image, [], tile.Bounds, 0, CanvasFrameIdentity.Default());
        Assert.That(frame.WorldToRaster(1252, 7000.5), Is.EqualTo(new ScreenPoint(4, 2)));
        Assert.That(frame.RasterToWorld(4, 2), Is.EqualTo((1252d, 7000.5)));
        var pixels = new byte[256];
        image.CopyPixels(pixels, 32, 0);
        for (var index = 0; index < 64; index++)
        {
            var gray = (byte)(17 + index * 3);
            Assert.That(pixels[(index * 4)..(index * 4 + 4)], Is.EqualTo(new byte[] { gray, gray, gray, 255 }));
        }
    }

    private static ValueTask<System.IO.Stream> OpenRecordedTile(BackgroundTileDescriptor tile, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        // Lossless TIFF with a known Gray8 pattern; no consumer data is required to reproduce it.
        var pattern = Enumerable.Range(0, 64).Select(index => (byte)(17 + index * 3)).ToArray();
        var image = BitmapSource.Create(8, 8, 96, 96, PixelFormats.Gray8, null, pattern, 8);
        var encoder = new TiffBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        var stream = new System.IO.MemoryStream();
        encoder.Save(stream);
        stream.Position = 0;
        return ValueTask.FromResult<System.IO.Stream>(stream);
    }

    [Test]
    public async Task EncodedTileSourceMapsCameraOrientationBeforeDisplay()
    {
        var tile = new BackgroundTileDescriptor("camera", "tile", 2, new SpatialBounds(0, 0, 4, 2), 8, 8);
        var source = new EncodedImageTileSource(OpenRecordedTile, Rotation.Rotate90);
        var result = await source.ResolveAsync(new BackgroundTileRequest(tile, 0));
        Assert.That(result.Pixels[0], Is.EqualTo(17 + 56 * 3));
        Assert.That(result.Pixels[7], Is.EqualTo(17));
    }

    [Test]
    public async Task EncodedTileSourceReturnsCanonicalReducedMip()
    {
        var tile = new BackgroundTileDescriptor("camera", "tile", 2, new SpatialBounds(0, 0, 4, 2), 8, 8);
        var source = new EncodedImageTileSource(OpenRecordedTile);
        var result = await source.ResolveAsync(new BackgroundTileRequest(tile, 1));
        Assert.That((result.Width, result.Height), Is.EqualTo((4, 4)));
        Assert.That(result.Pixels[0], Is.LessThan(result.Pixels[^1]));
    }

    [Test]
    public async Task ExternalHost_MaterializesResidentPayloadAndPublishesNeutralFrame()
    {
        using var host = new ExternalHost();
        var control = new CanvasControl
        {
            SceneSource = host.SceneSource,
            ProviderSet = host.ProviderSet
        };
        var request = host.CreateRequest(1);
        var completed = new TaskCompletionSource<BackgroundTilePayload>(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.That(host.Materializer.Request(
            request,
            new object(),
            CancellationToken.None,
            onCompleted: payload => completed.TrySetResult(payload)), Is.True);

        var payload = await completed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var identity = host.SceneSource.Identity;
        using var compositor = new ZeroCopyBitmapFactory(64, 48);
        var raster = compositor.RenderMaterialSnapshot([request.Descriptor], new CameraSnapshot(0.64, 0.48, 0, 0),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [request.CacheKey] = payload });
        var frame = new CanvasFrame(
            raster,
            [host.Item],
            host.SceneSource.SceneBounds,
            host.SceneSource.TotalItemCount,
            identity);

        control.PublishFrame(frame);
        control.SetSceneBounds(host.SceneSource.SceneBounds);
        control.SetViewportSize(100, 100);
        control.SelectAtViewportPoint(new Point(20, 20));
        var visual = new Border();
        control.RegisterItemVisual(visual, host.Item.Tooltip);

        Assert.Multiple(() =>
        {
            Assert.That(payload.Request.CacheKey, Is.EqualTo(request.CacheKey));
            Assert.That(payload.Width, Is.EqualTo(4));
            Assert.That(host.Source.ResolveCount, Is.EqualTo(1));
            Assert.That(host.SceneSource.TryReadResidentPixel(20, 20, 1, out var sample), Is.True);
            Assert.That(sample.TileId, Is.EqualTo("external-tile"));
            Assert.That(host.Source.ResolveCount, Is.EqualTo(1), "Resident inspection must not call the source.");
            Assert.That(control.ViewModel.VisibleItems[0].Id, Is.EqualTo("external-item"));
            Assert.That(control.SelectedItem?.Id, Is.EqualTo("external-item"));
            Assert.That(visual.ToolTip?.ToString(), Is.EqualTo(host.Item.Tooltip));
            Assert.That(frame.LayerPlan.Layers.Select(layer => layer.Kind), Is.EqualTo(Enum.GetValues<CanvasLayerKind>()));
        });
    }

    [Test]
    public void ExternalHost_SourceQualifiedMaterializerKeysRemainDistinct()
    {
        using var first = new ExternalHost("source-a");
        using var second = new ExternalHost("source-b");
        var firstCompleted = new TaskCompletionSource<BackgroundTilePayload>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondCompleted = new TaskCompletionSource<BackgroundTilePayload>(TaskCreationOptions.RunContinuationsAsynchronously);

        Assert.That(first.Materializer.Request(first.TileRequest, new object(), CancellationToken.None, payload => firstCompleted.TrySetResult(payload)), Is.True);
        Assert.That(second.Materializer.Request(second.TileRequest, new object(), CancellationToken.None, payload => secondCompleted.TrySetResult(payload)), Is.True);

        Assert.Multiple(() =>
        {
            Assert.That(firstCompleted.Task.GetAwaiter().GetResult().Request.CacheKey.SourceId, Is.EqualTo("source-a"));
            Assert.That(secondCompleted.Task.GetAwaiter().GetResult().Request.CacheKey.SourceId, Is.EqualTo("source-b"));
            Assert.That(first.Materializer.ResidentCount, Is.EqualTo(1));
            Assert.That(second.Materializer.ResidentCount, Is.EqualTo(1));
        });
    }

    [Test]
    public async Task ExternalHost_DisposeCancelsOutstandingMaterialization()
    {
        var host = new ExternalHost();
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Source.Started = started;
        host.Source.Release = release;
        var callbackCount = 0;

        Assert.That(host.Materializer.Request(
            host.TileRequest,
            new object(),
            CancellationToken.None,
            onCompleted: _ => Interlocked.Increment(ref callbackCount),
            onFailed: ex => throw new AssertionException($"Unexpected failure callback after disposal: {ex.Message}")), Is.True);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        host.Dispose();
        release.SetResult();

        await Task.Delay(200);
        Assert.Multiple(() =>
        {
            Assert.That(callbackCount, Is.EqualTo(0), "Disposing while work is active must not deliver a completion callback.");
            Assert.That(host.Source.ResolveCount, Is.EqualTo(1), "The source must have attempted one resolve before disposal canceled it.");
        });
    }

    [Test]
    public void MaterialSnapshotIgnoresUnlistedAndStaleNeighborsAtTileEdges()
    {
        var shown = new BackgroundTileDescriptor("camera", "left", 3, new SpatialBounds(0, 0, 4, 4), 4, 4);
        var hidden = new BackgroundTileDescriptor("camera", "right", 2, new SpatialBounds(4, 0, 4, 4), 4, 4);
        var current = new BackgroundTileDescriptor("camera", "right", 3, hidden.Bounds, 4, 4, placeholderValue: 77);
        var left = new BackgroundTilePayload(new BackgroundTileRequest(shown, 1), [21, 21, 21, 21]);
        var stale = new BackgroundTilePayload(new BackgroundTileRequest(hidden, 1), [250, 250, 250, 250]);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>
        {
            [left.Request.CacheKey] = left, [stale.Request.CacheKey] = stale
        };
        using var renderer = new ZeroCopyBitmapFactory(8, 4);
        var image = renderer.RenderMaterialSnapshot([shown, current], new CameraTransform().Capture(), resident);
        var pixels = new byte[128];
        image.CopyPixels(pixels, 32, 0);
        Assert.That(pixels[3 * 4], Is.EqualTo(21));
        Assert.That(pixels[4 * 4], Is.EqualTo(77));
    }

    [Test]
    public void MapAndDetailChooseIndependentMipsFromSharedResidentData()
    {
        var bounds = new SpatialBounds(0, 0, 16, 16);
        var top = new BackgroundTileDescriptor("top", "same-station", 1, bounds, 16, 16);
        var bottom = new BackgroundTileDescriptor("bottom", "same-station", 1, bounds, 16, 16);
        var mapCamera = new CameraSnapshot(0.25, 0.25, 0, 0);
        var detailCamera = new CameraSnapshot(2, 2, -8, -8);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>();
        void Add(BackgroundTileDescriptor descriptor, CameraSnapshot camera, byte gray)
        {
            var request = new BackgroundTileRequest(descriptor, BackgroundTileMipPolicy.SelectMipLevel(camera, descriptor));
            var (width, height) = request.CanonicalDimensions;
            resident.Add(request.CacheKey, new BackgroundTilePayload(request, Enumerable.Repeat(gray, width * height).ToArray()));
        }
        Add(top, mapCamera, 35);
        Add(bottom, mapCamera, 80);
        Add(top, detailCamera, 200);
        using var renderer = new ZeroCopyBitmapFactory(4, 4);
        byte Sample(BackgroundTileDescriptor tile, CameraSnapshot camera)
        {
            var pixels = new byte[64];
            renderer.RenderMaterialSnapshot([tile], camera, resident).CopyPixels(pixels, 16, 0);
            return pixels[0];
        }
        Assert.That(Sample(top, mapCamera), Is.EqualTo(35));
        Assert.That(Sample(bottom, mapCamera), Is.EqualTo(80));
        Assert.That(Sample(top, detailCamera), Is.EqualTo(200));
    }

    [Test]
    public void SwitchingNamedSourcesRejectsLateFramesBeforeReplacementPublishes()
    {
        using var first = new ExternalHost("A");
        using var second = new ExternalHost("B");
        var control = new CanvasControl { SceneSource = first.SceneSource };
        using var renderer = new ZeroCopyBitmapFactory(8, 8);
        var bitmap = renderer.RenderMaterialSnapshot([], new CameraTransform().Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>());
        CanvasFrame Frame(ExternalHost host) => new(bitmap, [host.Item], host.SceneSource.SceneBounds, 1, host.SceneSource.Identity);
        var published = new List<string>();
        control.FramePublished += (_, frame) => published.Add(frame.Identity.SourceSessionId);
        control.PublishFrame(Frame(first));
        control.SceneSource = second.SceneSource;
        Assert.That(control.ViewModel.VisibleItems, Is.Empty);
        control.PublishFrame(Frame(first));
        control.PublishFrame(Frame(second));
        control.PublishFrame(Frame(first));
        Assert.That(published, Is.EqualTo(new[] { "A", "B" }));
    }

    private sealed class ExternalHost : IDisposable
    {
        public ExternalHost(string sourceId = "source-a")
        {
            Source = new ExternalTileSource(sourceId);
            Coordinator = new TileWorkCoordinator();
            Materializer = new BackgroundTileMaterializer(Source, Coordinator, 1024);
            Item = new ExternalItem("external-item", new SpatialBounds(10, 10, 30, 30), "external tooltip");
            SceneSource = new ExternalSceneSource(Materializer, TileRequest, Item, sourceId);
            ProviderSet = new ExternalProviderSet();
        }

        public ExternalTileSource Source { get; }
        public TileWorkCoordinator Coordinator { get; }
        public BackgroundTileMaterializer Materializer { get; }
        public BackgroundTileRequest TileRequest => new(
            new BackgroundTileDescriptor(
                Source.SourceId,
                "external-tile",
                3,
                new SpatialBounds(0, 0, 100, 100),
                8,
                8),
            0);

        public BackgroundTileRequest CreateRequest(int mipLevel) => new(
            TileRequest.Descriptor,
            mipLevel);
        public ExternalItem Item { get; }
        public ExternalSceneSource SceneSource { get; }
        public ExternalProviderSet ProviderSet { get; }

        public void Dispose()
        {
            Materializer.Dispose();
            Coordinator.Dispose();
        }
    }

    private sealed class ExternalTileSource(string sourceId) : IBackgroundTileSource
    {
        public string SourceId { get; } = sourceId;
        public int ResolveCount { get; private set; }
        public TaskCompletionSource? Started { get; set; }
        public TaskCompletionSource? Release { get; set; }

        public async ValueTask<BackgroundTilePayload> ResolveAsync(BackgroundTileRequest request, CancellationToken cancellationToken = default)
        {
            ResolveCount++;
            Started?.TrySetResult();
            if (Release is not null)
            {
                await Release.Task.WaitAsync(cancellationToken);
            }
            cancellationToken.ThrowIfCancellationRequested();
            var (width, height) = request.CanonicalDimensions;
            return new BackgroundTilePayload(request, Enumerable.Repeat((byte)42, width * height).ToArray());
        }
    }

    private sealed class ExternalSceneSource : ICanvasSceneSource
    {
        private readonly BackgroundTileMaterializer _materializer;
        private readonly BackgroundTileRequest _request;

        public ExternalSceneSource(BackgroundTileMaterializer materializer, BackgroundTileRequest request, ExternalItem item, string sourceId)
        {
            _materializer = materializer;
            _request = request;
            Item = item;
            Identity = new CanvasFrameIdentity(sourceId, 1, new CanvasLayerRevisionVector(1, 2, 3, 4, 5), 1, 1, 1);
        }

        public ExternalItem Item { get; }
        public CanvasFrameIdentity Identity { get; }
        public SpatialBounds SceneBounds { get; } = new(0, 0, 100, 100);
        public int TotalItemCount => 1;

#pragma warning disable CS0067
        public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;
#pragma warning restore CS0067

        public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds viewport) => [Item];
        public IReadOnlyList<ICanvasItem> QueryPoint(double worldX, double worldY) => [Item];

        public bool TryReadResidentPixel(double worldX, double worldY, int mipLevel, out CanvasPixelSample sample)
        {
            if (_materializer.TryGetBestResident(new BackgroundTileRequest(_request.Descriptor, mipLevel), out var payload))
            {
                sample = new CanvasPixelSample(payload.Pixels[0], 0, payload.Request.Descriptor.TileId, "resident");
                return true;
            }

            sample = default;
            return false;
        }
    }

    private sealed class ExternalItem(string id, SpatialBounds bounds, string tooltip) : ICanvasItem
    {
        public string Id { get; } = id;
        public SpatialBounds Bounds { get; } = bounds;
        public string Tooltip { get; } = tooltip;
    }

    private sealed class ExternalProviderSet : ICanvasProviderSet
    {
        public IReadOnlyList<ICanvasLabelProvider> AnnotationLabelProviders { get; } = [];

        public ICanvasItemVisualProvider? AnnotationVisualProvider => null;
    }
}
