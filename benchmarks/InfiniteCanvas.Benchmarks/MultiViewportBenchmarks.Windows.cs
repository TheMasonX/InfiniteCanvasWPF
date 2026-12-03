#if WINDOWS
using BenchmarkDotNet.Attributes;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Benchmarks;

/// <summary>Warm raster time for a full update of every active pane on one workstation.</summary>
[MemoryDiagnoser]
public class MultiViewportBenchmarks
{
    [Params(1, 2, 3, 4)] public int Panes { get; set; }
    private readonly List<ZeroCopyBitmapFactory> _renderers = [];
    private readonly List<BackgroundTileDescriptor[]> _visible = [];
    private readonly Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> _resident = [];
    private int _step;

    [GlobalSetup]
    public void Setup()
    {
        for (var i = 0; i < Panes; i++)
        {
            var overview = i < 2;
            _renderers.Add(new ZeroCopyBitmapFactory(overview ? 480 : 320, overview ? 720 : 240));
            var tile = new BackgroundTileDescriptor(i % 2 == 0 ? "top" : "bottom", "station", 0,
                new SpatialBounds(0, 0, 2048, 4096), 2048, 4096);
            _visible.Add([tile]);
            var request = new BackgroundTileRequest(tile, overview ? 2 : 0);
            var (w, h) = request.CanonicalDimensions;
            var pixels = new byte[w * h];
            new Random(17 + i % 2).NextBytes(pixels);
            _resident.Add(request.CacheKey, new BackgroundTilePayload(request, pixels));
        }
    }

    [Benchmark]
    public void RenderActivePanes()
    {
        var offset = -(_step++ & 127) * 0.5;
        for (var i = 0; i < Panes; i++)
        {
            var camera = i < 2 ? new CameraSnapshot(0.25, 0.25, 0, offset) : new CameraSnapshot(2, 2, -600, -1000 + offset);
            _renderers[i].RenderMaterialSnapshot(_visible[i], camera, _resident);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        foreach (var renderer in _renderers) renderer.Dispose();
    }
}
#endif
