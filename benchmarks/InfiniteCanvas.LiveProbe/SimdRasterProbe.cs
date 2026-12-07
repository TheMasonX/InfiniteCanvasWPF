using System.Diagnostics;
using System.Runtime.Intrinsics.X86;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

internal static class SimdRasterProbe
{
    public static void Run()
    {
        const int width = 1921;
        const int height = 1080;
        var tile = new SampleImageTile("blend", new SpatialBounds(0, 0, width * 2, height * 2 + 2),
            width * 2, height * 2 + 2, () => throw new InvalidOperationException(), []);
        var random = new Random(17);
        var mip = new byte[width * (height + 1)];
        var raw = new byte[(width * 2 + 1) * (height * 2 + 1)];
        random.NextBytes(mip);
        random.NextBytes(raw);
        var payload = new BackgroundTilePayload(tile.CreateBackgroundTileRequest(1), mip);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload };
        BackgroundTileDescriptor[] tiles = [payload.Request.Descriptor];
        using var factory = new ZeroCopyBitmapFactory(width, height);
        Measure("blend", () => factory.RenderMaterialSnapshot(tiles, new CameraSnapshot(0.5, 0.5, 0, -0.375), resident));
        Measure("reduce", () => SampleImageGenerator.ReduceGray8Box(raw, (width * 2 + 1, height * 2 + 1), (width + 1, height + 1)));
    }

    private static void Measure(string name, Func<object> run)
    {
        var samples = new double[60];
        for (var i = -15; i < samples.Length; i++)
        {
            var start = Stopwatch.GetTimestamp();
            GC.KeepAlive(run());
            if (i >= 0) samples[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
        Array.Sort(samples);
        Console.WriteLine($"{name}, AVX2={Avx2.IsSupported}, median={(samples[29]+samples[30])/2:F3}ms, p95={samples[56]:F3}ms");
    }
}
