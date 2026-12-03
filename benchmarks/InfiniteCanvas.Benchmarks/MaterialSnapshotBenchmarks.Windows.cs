#if WINDOWS
using BenchmarkDotNet.Attributes;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Benchmarks;

[MemoryDiagnoser]
public class MaterialSnapshotBenchmarks
{
    private ZeroCopyBitmapFactory _renderer = null!;
    private BackgroundTileDescriptor[] _tiles = [];
    private readonly Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> _resident = new();
    private int _step;

    [GlobalSetup]
    public void Setup()
    {
        _renderer = new ZeroCopyBitmapFactory(1920, 1080);
        _tiles = Enumerable.Range(0, 4).Select(i => new BackgroundTileDescriptor("camera", i.ToString(), 1,
            new SpatialBounds(i % 2 * 2048, i / 2 * 1024, 2048, 1024), 4096, 2048)).ToArray();
        foreach (var tile in _tiles)
        {
            var request = new BackgroundTileRequest(tile, 2);
            var (width, height) = request.CanonicalDimensions;
            var bytes = new byte[width * height];
            new Random(17).NextBytes(bytes);
            _resident.Add(request.CacheKey, new BackgroundTilePayload(request, bytes));
        }
    }

    [Benchmark]
    public object PanRecordedMaterial()
    {
        var camera = new CameraSnapshot(0.5, 0.625, 0, -(_step++ & 127) * 0.75);
        return _renderer.RenderMaterialSnapshot(_tiles, camera, _resident);
    }

    [GlobalCleanup]
    public void Cleanup() => _renderer.Dispose();
}
#endif
