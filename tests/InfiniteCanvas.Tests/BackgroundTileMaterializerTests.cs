using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Tests;

[TestFixture]
public class BackgroundTileMaterializerTests
{
    [Test]
    public void Request_CoalescesEqualVariantAndCachesValidatedPayload()
    {
        var source = new CountingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 1);
        var completed = new ManualResetEventSlim();
        var coalescedCompleted = new ManualResetEventSlim();

        Assert.That(materializer.Request(request, new object(), CancellationToken.None, _ => completed.Set()), Is.True);
        Assert.That(materializer.Request(request, new object(), CancellationToken.None, _ => coalescedCompleted.Set()), Is.True);
        Assert.That(completed.Wait(TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(coalescedCompleted.Wait(TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.TryGetResident(request, out var payload), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(source.RequestCount, Is.EqualTo(1));
            Assert.That(payload.Width, Is.EqualTo(4));
            Assert.That(payload.Height, Is.EqualTo(2));
            Assert.That(materializer.UsedBytes, Is.EqualTo(8));
        }
    }

    [Test]
    public void EquivalentSampleTileRequestsUseCanonicalSourceAndOneAdmission()
    {
        var source = new CountingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var tile = new SampleImageTile(
            "tile",
            new SpatialBounds(0, 0, 8, 4),
            8,
            4,
            () => new byte[32],
            []);
        var tileRequest = tile.CreateBackgroundTileRequest(mipLevel: 1);
        var directRequest = new BackgroundTileRequest(
            new BackgroundTileDescriptor(
                SampleImageTile.SourceId,
                tile.Id,
                tile.CurrentGenerationEpoch,
                tile.Bounds,
                tile.PixelWidth,
                tile.PixelHeight,
                tile.PlaceholderValue),
            mipLevel: 1);

        Assert.That(tileRequest.CacheKey, Is.EqualTo(directRequest.CacheKey));
        Assert.That(materializer.Request(tileRequest, new object(), CancellationToken.None), Is.True);
        Assert.That(materializer.Request(directRequest, new object(), CancellationToken.None), Is.True);
        Assert.That(SpinWait.SpinUntil(() => materializer.ResidentCount == 1, TimeSpan.FromSeconds(2)), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(source.RequestCount, Is.EqualTo(1));
            Assert.That(materializer.GetDiagnosticsSnapshot().InFlightCount, Is.Zero);
            Assert.That(materializer.ResidentCount, Is.EqualTo(1));
        }
    }

    [Test]
    public void AdvanceScene_DiscardsCompletionFromPreviousScene()
    {
        var source = new BlockingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);

        Assert.That(materializer.Request(request, new object(), CancellationToken.None), Is.True);
        Assert.That(source.Started.Wait(TimeSpan.FromSeconds(2)), Is.True);
        materializer.AdvanceScene();
        source.Release.Set();

        Assert.That(SpinWait.SpinUntil(() => coordinator.GetCounters().PendingCount == 0, TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.TryGetResident(request, out _), Is.False);
        Assert.That(materializer.UsedBytes, Is.Zero);
        Assert.That(SpinWait.SpinUntil(
            () => materializer.GetDiagnosticsSnapshot().CancellationCount == 1,
            TimeSpan.FromSeconds(2)), Is.True);
    }

    [Test]
    public void AdvanceScene_SameKeyReRequestUsesReplacementAttempt()
    {
        var source = new CancelAndReRequestSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);

        Assert.That(materializer.Request(request, new object(), CancellationToken.None), Is.True);
        Assert.That(source.FirstStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        materializer.AdvanceScene();
        Assert.That(materializer.Request(request, new object(), CancellationToken.None), Is.True);
        Assert.That(source.SecondStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        source.ReleaseFirst.Set();
        Assert.That(source.FirstStopped.Wait(TimeSpan.FromSeconds(2)), Is.True);
        source.ReleaseSecond.Set();

        Assert.That(SpinWait.SpinUntil(
            () => materializer.TryGetResident(request, out _),
            TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.UsedBytes, Is.EqualTo(32));
        Assert.That(materializer.GetDiagnosticsSnapshot().InFlightCount, Is.Zero);
    }

    [Test]
    public void AdvanceScene_ResetCompletionOldBeforeReplacementKeepsReplacementResident()
    {
        AssertResetCompletionOrder(replacementCompletesFirst: false);
    }

    [Test]
    public void AdvanceScene_ResetCompletionReplacementBeforeOldKeepsReplacementResident()
    {
        AssertResetCompletionOrder(replacementCompletesFirst: true);
    }

    [Test]
    public void CanceledSuccess_DoesNotInstallResidentPayload()
    {
        var source = new CanceledSuccessSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);

        Assert.That(materializer.Request(request, new object(), CancellationToken.None), Is.True);
        Assert.That(source.Started.Wait(TimeSpan.FromSeconds(2)), Is.True);

        materializer.AdvanceScene();
        source.Release.Set();

        Assert.That(SpinWait.SpinUntil(
            () => materializer.GetDiagnosticsSnapshot().InFlightCount == 0,
            TimeSpan.FromSeconds(2)), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(materializer.TryGetResident(request, out _), Is.False);
            Assert.That(materializer.UsedBytes, Is.Zero);
            Assert.That(coordinator.GetCounters().CanceledCount, Is.EqualTo(1));
        }
    }

    private static void AssertResetCompletionOrder(bool replacementCompletesFirst)
    {
        var source = new ResetCompletionOrderSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);
        var oldCompleted = 0;
        var replacementCompleted = 0;

        Assert.That(materializer.Request(
            request,
            new object(),
            CancellationToken.None,
            _ => Interlocked.Increment(ref oldCompleted)), Is.True);
        Assert.That(source.OldStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        materializer.AdvanceScene();
        Assert.That(materializer.Request(
            request,
            new object(),
            CancellationToken.None,
            _ => Interlocked.Increment(ref replacementCompleted)), Is.True);
        Assert.That(source.ReplacementStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        if (replacementCompletesFirst)
        {
            source.ReleaseReplacement.Set();
            Assert.That(source.ReplacementStopped.Wait(TimeSpan.FromSeconds(2)), Is.True);
            Assert.That(SpinWait.SpinUntil(() => replacementCompleted == 1, TimeSpan.FromSeconds(2)), Is.True);
            Assert.That(materializer.TryGetResident(request, out _), Is.True);
            source.ReleaseOld.Set();
        }
        else
        {
            source.ReleaseOld.Set();
            Assert.That(source.OldStopped.Wait(TimeSpan.FromSeconds(2)), Is.True);
            Assert.That(oldCompleted, Is.Zero);
            Assert.That(materializer.TryGetResident(request, out _), Is.False);
            source.ReleaseReplacement.Set();
        }

        Assert.That(source.ReplacementStopped.Wait(TimeSpan.FromSeconds(2)), Is.True);
        // InFlightCount is decremented inside the materializer's work-level completion
        // callback, before the coordinator dispatches the claimant callback below it.
        // Wait for the actual consumer-visible callback instead of racing that dispatch.
        Assert.That(SpinWait.SpinUntil(
            () => replacementCompleted == 1,
            TimeSpan.FromSeconds(2)), Is.True,
            "The replacement claimant callback must be delivered after its payload is committed.");
        Assert.That(SpinWait.SpinUntil(
            () => materializer.GetDiagnosticsSnapshot().InFlightCount == 0,
            TimeSpan.FromSeconds(2)), Is.True);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(oldCompleted, Is.Zero);
            Assert.That(replacementCompleted, Is.EqualTo(1));
            Assert.That(materializer.TryGetResident(request, out _), Is.True);
            Assert.That(materializer.UsedBytes, Is.EqualTo(32));
            Assert.That(materializer.GetDiagnosticsSnapshot().InFlightCount, Is.Zero);
        }
    }

    [Test]
    public void Admission_UsesVariantByteCostAndPreservesPinnedVariant()
    {
        var source = new CountingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 40);
        var mip0 = CreateRequest("source", "tile", 1, mipLevel: 0);
        var mip1 = CreateRequest("source", "tile", 1, mipLevel: 1);
        materializer.SetPinnedKeys([mip0.CacheKey]);

        Assert.That(materializer.Request(mip0, new object(), CancellationToken.None), Is.True);
        Assert.That(materializer.Request(mip1, new object(), CancellationToken.None), Is.True);
        Assert.That(SpinWait.SpinUntil(() => materializer.ResidentCount == 2, TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.Request(CreateRequest("source", "other", 1, 0), new object(), CancellationToken.None), Is.False);
        Assert.That(materializer.TryGetResident(mip0, out _), Is.True);
        Assert.That(materializer.GetDiagnosticsSnapshot().AdmissionRejectionCount, Is.EqualTo(1));
    }

    [Test]
    public void Request_RejectsPayloadForDifferentCacheKey()
    {
        var source = new MismatchedSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var request = CreateRequest("source", "tile", 1, mipLevel: 1);
        var failed = new ManualResetEventSlim();

        Assert.That(materializer.Request(request, new object(), CancellationToken.None, onFailed: _ => failed.Set()), Is.True);
        Assert.That(failed.Wait(TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.TryGetResident(request, out _), Is.False);
        Assert.That(materializer.UsedBytes, Is.Zero);
    }

    [Test]
    public void MissingSelectedMip_StillRequestsWhenFallbackIsResident()
    {
        var source = new CountingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var mip0 = CreateRequest("source", "tile", 1, mipLevel: 0);
        var mip1 = CreateRequest("source", "tile", 1, mipLevel: 1);

        Assert.That(materializer.Request(mip0, new object(), CancellationToken.None), Is.True);
        Assert.That(SpinWait.SpinUntil(() => materializer.TryGetResident(mip0, out _), TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.TryGetBestResident(mip1, out var fallback), Is.True);
        Assert.That(fallback.Request.MipLevel, Is.EqualTo(0));

        Assert.That(materializer.Request(mip1, new object(), CancellationToken.None), Is.True);
        Assert.That(SpinWait.SpinUntil(() => materializer.TryGetResident(mip1, out _), TimeSpan.FromSeconds(2)), Is.True);

        Assert.That(source.RequestCount, Is.EqualTo(2));
    }

    [Test]
    public void ClaimantCancellation_ReleasesMaterializerReservation()
    {
        var source = new BlockingSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        using var frame = new CancellationTokenSource();
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);

        Assert.That(materializer.Request(request, new object(), frame.Token), Is.True);
        Assert.That(source.Started.Wait(TimeSpan.FromSeconds(2)), Is.True);

        frame.Cancel();
        source.Release.Set();
        Assert.That(SpinWait.SpinUntil(
            () => coordinator.GetCounters().PendingCount == 0,
            TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.UsedBytes, Is.Zero);
        Assert.That(materializer.GetDiagnosticsSnapshot().CancellationCount, Is.EqualTo(1));
    }

    [Test]
    public void QueuedCancellation_ReleasesMaterializerReservation()
    {
        var source = new BlockingSource();
        using var coordinator = new TileWorkCoordinator(maxConcurrency: 1);
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var firstRequest = CreateRequest("source", "first", 1, mipLevel: 0);
        var queuedRequest = CreateRequest("source", "queued", 1, mipLevel: 0);

        Assert.That(materializer.Request(firstRequest, new object(), CancellationToken.None), Is.True);
        Assert.That(source.Started.Wait(TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.Request(queuedRequest, new object(), CancellationToken.None), Is.True);

        coordinator.PublishInterestSet(ViewportInterestSet.Empty);
        source.Release.Set();

        Assert.That(SpinWait.SpinUntil(
            () => materializer.TryGetResident(firstRequest, out _)
                && materializer.GetDiagnosticsSnapshot().InFlightCount == 0,
            TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.UsedBytes, Is.EqualTo(32));
    }

    [Test]
    public void CancelAndReRequest_PreservesResidentByteAccounting()
    {
        var source = new CancelAndReRequestSource();
        using var coordinator = new TileWorkCoordinator();
        using var materializer = new BackgroundTileMaterializer(source, coordinator, maxBytes: 64);
        var firstClaimant = new object();
        var request = CreateRequest("source", "tile", 1, mipLevel: 0);

        Assert.That(materializer.Request(request, firstClaimant, CancellationToken.None), Is.True);
        Assert.That(source.FirstStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        coordinator.RemoveAllClaimants(firstClaimant);

        Assert.That(materializer.Request(request, new object(), CancellationToken.None), Is.True);
        Assert.That(source.SecondStarted.Wait(TimeSpan.FromSeconds(2)), Is.True);

        source.ReleaseFirst.Set();
        Assert.That(source.FirstStopped.Wait(TimeSpan.FromSeconds(2)), Is.True);
        source.ReleaseSecond.Set();

        Assert.That(SpinWait.SpinUntil(
            () => materializer.TryGetResident(request, out _),
            TimeSpan.FromSeconds(2)), Is.True);
        Assert.That(materializer.UsedBytes, Is.EqualTo(32));
    }

    [Test]
    public void Payload_OwnsSourceBytesAndExposesReadOnlyMemory()
    {
        var request = CreateRequest("source", "tile", 1, mipLevel: 1);
        var sourcePixels = Enumerable.Repeat((byte)17, 8).ToArray();
        var payload = new BackgroundTilePayload(request, sourcePixels);

        sourcePixels[0] = 99;

        Assert.Multiple(() =>
        {
            Assert.That(payload.Pixels[0], Is.EqualTo(17));
            Assert.That(payload.Pixels.Count, Is.EqualTo(8));
        });
    }

    private static BackgroundTileRequest CreateRequest(string sourceId, string tileId, long revision, int mipLevel) =>
        new(new BackgroundTileDescriptor(sourceId, tileId, revision, new SpatialBounds(0, 0, 8, 4), 8, 4), mipLevel);

    private sealed class CountingSource : IBackgroundTileSource
    {
        public int RequestCount;

        public ValueTask<BackgroundTilePayload> ResolveAsync(BackgroundTileRequest request, CancellationToken cancellationToken = default)
        {
            Interlocked.Increment(ref RequestCount);
            var (width, height) = request.CanonicalDimensions;
            return ValueTask.FromResult(new BackgroundTilePayload(request, new byte[width * height]));
        }
    }

    private sealed class BlockingSource : IBackgroundTileSource
    {
        public ManualResetEventSlim Started { get; } = new();
        public ManualResetEventSlim Release { get; } = new();

        public async ValueTask<BackgroundTilePayload> ResolveAsync(BackgroundTileRequest request, CancellationToken cancellationToken = default)
        {
            Started.Set();
            await Task.Run(Release.Wait);
            cancellationToken.ThrowIfCancellationRequested();
            var (width, height) = request.CanonicalDimensions;
            return new BackgroundTilePayload(request, new byte[width * height]);
        }
    }

    private sealed class MismatchedSource : IBackgroundTileSource
    {
        public ValueTask<BackgroundTilePayload> ResolveAsync(BackgroundTileRequest request, CancellationToken cancellationToken = default)
        {
            var mismatchedRequest = CreateRequest("other-source", request.Descriptor.TileId, request.Descriptor.ContentRevision, request.MipLevel);
            var (width, height) = mismatchedRequest.CanonicalDimensions;
            return ValueTask.FromResult(new BackgroundTilePayload(mismatchedRequest, new byte[width * height]));
        }
    }

    private sealed class CancelAndReRequestSource : IBackgroundTileSource
    {
        private int _requestCount;

        public ManualResetEventSlim FirstStarted { get; } = new();
        public ManualResetEventSlim FirstStopped { get; } = new();
        public ManualResetEventSlim ReleaseFirst { get; } = new();
        public ManualResetEventSlim SecondStarted { get; } = new();
        public ManualResetEventSlim ReleaseSecond { get; } = new();

        public async ValueTask<BackgroundTilePayload> ResolveAsync(
            BackgroundTileRequest request,
            CancellationToken cancellationToken = default)
        {
            var invocation = Interlocked.Increment(ref _requestCount);
            if (invocation == 1)
            {
                FirstStarted.Set();
                await Task.Run(ReleaseFirst.Wait);
                FirstStopped.Set();
                cancellationToken.ThrowIfCancellationRequested();
            }
            else
            {
                SecondStarted.Set();
                await Task.Run(ReleaseSecond.Wait);
            }

            var (width, height) = request.CanonicalDimensions;
            return new BackgroundTilePayload(request, new byte[width * height]);
        }
    }

    private sealed class CanceledSuccessSource : IBackgroundTileSource
    {
        public ManualResetEventSlim Started { get; } = new();
        public ManualResetEventSlim Release { get; } = new();

        public async ValueTask<BackgroundTilePayload> ResolveAsync(
            BackgroundTileRequest request,
            CancellationToken cancellationToken = default)
        {
            Started.Set();
            await Task.Run(Release.Wait);
            var (width, height) = request.CanonicalDimensions;
            return new BackgroundTilePayload(request, new byte[width * height]);
        }
    }

    private sealed class ResetCompletionOrderSource : IBackgroundTileSource
    {
        private int _requestCount;

        public ManualResetEventSlim OldStarted { get; } = new();
        public ManualResetEventSlim OldStopped { get; } = new();
        public ManualResetEventSlim ReleaseOld { get; } = new();
        public ManualResetEventSlim ReplacementStarted { get; } = new();
        public ManualResetEventSlim ReplacementStopped { get; } = new();
        public ManualResetEventSlim ReleaseReplacement { get; } = new();

        public async ValueTask<BackgroundTilePayload> ResolveAsync(
            BackgroundTileRequest request,
            CancellationToken cancellationToken = default)
        {
            var invocation = Interlocked.Increment(ref _requestCount);
            if (invocation == 1)
            {
                OldStarted.Set();
                await Task.Run(ReleaseOld.Wait);
                OldStopped.Set();
            }
            else
            {
                ReplacementStarted.Set();
                await Task.Run(ReleaseReplacement.Wait);
                ReplacementStopped.Set();
            }

            var (width, height) = request.CanonicalDimensions;
            return new BackgroundTilePayload(request, new byte[width * height]);
        }
    }

}