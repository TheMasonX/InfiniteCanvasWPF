#if WINDOWS
using System.Globalization;
using BenchmarkDotNet.Attributes;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Benchmarks;

[SimpleJob(warmupCount: 2, iterationCount: 5, invocationCount: 1)]
[MemoryDiagnoser]
public class AnnotationRasterBenchmarks
{
    private static readonly IReadOnlyDictionary<string, object> EmptyFeatures =
        new Dictionary<string, object>();

    private ZeroCopyBitmapFactory? _bitmapFactory;
    private SampleAnnotation[]? _annotations;
    private CameraSnapshot _camera;

    [Params(100_000, 1_000_000)]
    public int AnnotationCount { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        _bitmapFactory = new ZeroCopyBitmapFactory(1_920, 1_080);
        _camera = new CameraSnapshot(1, 1, 0, 0);
        _annotations = new SampleAnnotation[AnnotationCount];
        for (var index = 0; index < AnnotationCount; index++)
        {
            var x = (index % 1_000) * 1.8;
            var y = (index / 1_000) * 1.0;
            var id = index.ToString(CultureInfo.InvariantCulture);
            _annotations[index] = new SampleAnnotation(
                id,
                "benchmark-tile",
                id,
                new SpatialBounds(x, y, 1, 1),
                new Bgra32Color(220, 80, 40, 255),
                "Benchmark",
                static () => EmptyFeatures,
                0,
                0,
                []);
        }
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        _bitmapFactory?.Dispose();
    }

    [Benchmark]
    public object RasterizeAggregateAnnotationBoxes()
    {
        return _bitmapFactory!.GenerateFrozenBitmap(
            [],
            _annotations!,
            _camera,
            showBackgroundImages: false,
            showSparseImageTiles: false,
            showAnnotationBoxes: true,
            annotationBoxRenderMode: AnnotationBoxRenderMode.Outline,
            annotationOutlineThickness: 1);
    }
}
#endif