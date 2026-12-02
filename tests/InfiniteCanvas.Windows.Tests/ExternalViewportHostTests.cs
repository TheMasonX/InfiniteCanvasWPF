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
        var frame = new CanvasFrame(
            CreateFrozenRaster(64, 48),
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

    private static BitmapSource CreateFrozenRaster(int width, int height)
    {
        var bitmap = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        bitmap.Freeze();
        return bitmap;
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
