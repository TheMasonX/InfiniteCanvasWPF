using System.Drawing;
using System.Drawing.Imaging;
using System.Windows.Media.Imaging;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Windows.Tests;

[TestFixture]
[Apartment(ApartmentState.STA)]
public class ZeroCopyBitmapFactoryTests
{
    [Test]
    public void GenerateFrozenBitmap_ReturnsCrossThreadSafeBgra32Image()
    {
        using var factory = new ZeroCopyBitmapFactory(100, 80);

        var bitmap = factory.GenerateFrozenBitmap(
            [new ScreenPoint(50, 40), new ScreenPoint(double.NaN, 0)]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bitmap.IsFrozen, Is.True);
            Assert.That(bitmap.PixelWidth, Is.EqualTo(100));
            Assert.That(bitmap.PixelHeight, Is.EqualTo(80));
            Assert.That(bitmap.Format, Is.EqualTo(System.Windows.Media.PixelFormats.Bgra32));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_RejectsUseAfterDispose()
    {
        var factory = new ZeroCopyBitmapFactory(10, 10);
        factory.Dispose();

        Assert.That(
            () => factory.GenerateFrozenBitmap([]),
            Throws.TypeOf<ObjectDisposedException>());
    }

    [Test]
    public void GenerateFrozenBitmap_ComposesImageTilesAndAnnotations()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 1, seed: 42)[0];
        using var factory = new ZeroCopyBitmapFactory(64, 32);

        var bitmap = factory.GenerateFrozenBitmap([tile], tile.Annotations, new CameraTransform().Capture());

        using (Assert.EnterMultipleScope())
        {
            Assert.That(bitmap.IsFrozen, Is.True);
            Assert.That(bitmap.PixelWidth, Is.EqualTo(64));
            Assert.That(bitmap.PixelHeight, Is.EqualTo(32));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_DrawsHigherPriorityOverlappingTileLast()
    {
        var lower = new SampleImageTile(
            "lower",
            new SpatialBounds(0, 0, 8, 8),
            8,
            8,
            () => Enumerable.Repeat((byte)40, 64).ToArray(),
            [],
            priority: 1);
        var higher = new SampleImageTile(
            "higher",
            new SpatialBounds(0, 0, 8, 8),
            8,
            8,
            () => Enumerable.Repeat((byte)200, 64).ToArray(),
            [],
            priority: 2);
        _ = lower.Pixels;
        _ = higher.Pixels;
        var tiles = new[] { higher, lower };
        var residentPayloads = tiles.ToDictionary(
            tile => tile.CreateBackgroundTileRequest(0).CacheKey,
            tile => new BackgroundTilePayload(tile.CreateBackgroundTileRequest(0), tile.Pixels));
        using var factory = new ZeroCopyBitmapFactory(8, 8);

        var bitmap = factory.GenerateFrozenBitmap(
            tiles,
            [],
            new CameraTransform().Capture(),
            residentPayloads);
        var pixels = new byte[8 * 8 * 4];
        bitmap.CopyPixels(pixels, 8 * 4, 0);

        Assert.That(ReadGray(pixels, 8, 0, 0), Is.EqualTo(200));
    }

    [Test]
    public void GenerateFrozenBitmap_ComposesAggregateAnnotationBoxes()
    {
        var annotation = new SampleAnnotation(
            "box",
            "tile",
            "object",
            new SpatialBounds(1, 1, 2, 2),
            new Bgra32Color(20, 40, 200, 255),
            "Scratch",
            static () => new Dictionary<string, object>(),
            0,
            0,
            []);
        using var factory = new ZeroCopyBitmapFactory(8, 8);

        var bitmap = factory.GenerateFrozenBitmap(
            [],
            [annotation],
            new CameraTransform().Capture(),
            showBackgroundImages: false,
            showSparseImageTiles: false,
            showAnnotationBoxes: true,
            annotationBoxRenderMode: AnnotationBoxRenderMode.Outline);
        var pixels = new byte[8 * 8 * 4];
        bitmap.CopyPixels(pixels, 8 * 4, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReadGray(pixels, 8, 1, 1), Is.EqualTo(20));
            Assert.That(pixels[((1 * 8) + 1) * 4 + 1], Is.EqualTo(40));
            Assert.That(pixels[((1 * 8) + 1) * 4 + 2], Is.EqualTo(200));
            Assert.That(ReadGray(pixels, 8, 0, 0), Is.EqualTo(0));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_GeneratesOnlyTilesWithVisiblePixels()
    {
        var tiles = SampleImageGenerator.GenerateSet(2, 64, 32, objectsPerTile: 0, columns: 2, seed: 42);
        using var factory = new ZeroCopyBitmapFactory(64, 32);

        factory.GenerateFrozenBitmap(tiles, [], new CameraTransform().Capture());
        SpinWait.SpinUntil(() => tiles[0].IsImageGenerated, TimeSpan.FromSeconds(1));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tiles[0].IsImageGenerated, Is.True);
            Assert.That(tiles[1].IsImageGenerated, Is.False);
        }
    }

    [Test]
    public void GenerateSet_UsesNativeGray8PixelsWithoutBitmapConversion()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 0, seed: 42)[0];

        _ = tile.Pixels;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.BitmapGenerationDuration, Is.Null);
            Assert.That(tile.BitmapConversionDuration, Is.Null);
        }
    }

    [Test]
    public void GenerateFrozenBitmap_DoesNotStartMissingTileBelowSparsePixelThreshold()
    {
        var tile = new SampleImageTile(
            "small-tile",
            new SpatialBounds(0, 0, 1, 1),
            64,
            32,
            () => Enumerable.Repeat((byte)77, 64 * 32).ToArray(),
            []);
        using var factory = new ZeroCopyBitmapFactory(64, 32);

        factory.GenerateFrozenBitmap(
            [tile],
            [],
            new CameraTransform().Capture(),
            minimumSparseTilePixelSize: 2);

        Assert.That(tile.IsImageGenerated, Is.False);
    }

    [Test]
    public void GenerateSet_BakesTileIndexIntoGray8Payload()
    {
        var tile = SampleImageGenerator.GenerateSet(
            1,
            64,
            32,
            targetValue: 128,
            noise: 0,
            objectsPerTile: 0,
            seed: 42)[0];
        Assert.That(tile.Pixels.Take(12 * 44).Any(value => value < 64), Is.True);
    }

    [Test]
    public void GenerateMonochromeMipPixels_BakesTileIndexAtEachMipResolution()
    {
        var native = SampleImageGenerator.GenerateMonochromeMipPixels(
            64,
            32,
            targetValue: 128,
            noise: 0,
            mipLevel: 0,
            circleCount: 0,
            tileLabel: "TILE-01");
        var mip = SampleImageGenerator.GenerateMonochromeMipPixels(
            64,
            32,
            targetValue: 128,
            noise: 0,
            mipLevel: 2,
            circleCount: 0,
            tileLabel: "TILE-01");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(native.Length, Is.EqualTo(64 * 32));
            Assert.That(mip.Length, Is.EqualTo(16 * 8));
            Assert.That(native.Take(12 * 44).Any(value => value < 64), Is.True);
            Assert.That(mip.Any(value => value < 64), Is.True);
        }
    }

    [Test]
    public void GenerateFrozenBitmap_SkipsTileIndexLabelsWhenBackgroundImagesHidden()
    {
        var tile = SampleImageGenerator.GenerateSet(
            1,
            64,
            32,
            targetValue: 128,
            noise: 0,
            objectsPerTile: 0,
            seed: 42)[0];
        using var factory = new ZeroCopyBitmapFactory(64, 32);

        var bitmap = factory.GenerateFrozenBitmap(
            [tile],
            [],
            new CameraTransform().Capture(),
            showImageTiles: false,
            showBackgroundImages: false);
        var pixels = new byte[64 * 32 * 4];
        bitmap.CopyPixels(pixels, 64 * 4, 0);

        Assert.That(pixels.All(p => p == 0), Is.True);
    }

    [Test]
    public void GenerateFrozenBitmap_ComposesPartiallyVisibleTiles()
    {
        var tiles = SampleImageGenerator.GenerateSet(
            2,
            64,
            32,
            targetValue: 128,
            noise: 0,
            objectsPerTile: 0,
            columns: 2,
            seed: 42);
        using var factory = new ZeroCopyBitmapFactory(64, 32);

        var bitmap = factory.GenerateFrozenBitmap(tiles, [], new CameraTransform().Capture());

        Assert.That(bitmap.IsFrozen, Is.True);
    }

    [Test]
    public void GenerateFrozenBitmap_PreservesExactPixelsForClampedTileBounds()
    {
        var pixels = Enumerable.Range(0, 16).Select(value => (byte)(10 + value)).ToArray();
        var tile = new SampleImageTile(
            "edge-tile",
            new SpatialBounds(-1, -1, 4, 4),
            4,
            4,
            () => pixels,
            []);
        _ = tile.Pixels;
        using var factory = new ZeroCopyBitmapFactory(4, 4);

        var bitmap = factory.GenerateFrozenBitmap([tile], [], new CameraTransform().Capture());
        var output = new byte[4 * 4 * 4];
        bitmap.CopyPixels(output, 4 * 4, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReadGray(output, 4, 0, 0), Is.EqualTo(15));
            Assert.That(ReadGray(output, 4, 2, 2), Is.EqualTo(25));
            Assert.That(ReadGray(output, 4, 3, 0), Is.EqualTo(0));
            Assert.That(output[((0 * 4) + 0) * 4 + 3], Is.EqualTo(byte.MaxValue));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_UsesResidentSelectedMip()
    {
        var tile = new SampleImageTile(
            "mip-tile",
            new SpatialBounds(0, 0, 8, 8),
            8,
            8,
            () => Enumerable.Repeat((byte)11, 64).ToArray(),
            [],
            mipPixelFactory: mipLevel => Enumerable.Repeat((byte)(40 + mipLevel), 16).ToArray());
        tile.TryGetPixelsNonBlocking(1, out _, out _);
        Assert.That(SpinWait.SpinUntil(() => tile.IsMipGenerated(1), TimeSpan.FromSeconds(1)), Is.True);
        using var factory = new ZeroCopyBitmapFactory(4, 4);
        var camera = new CameraTransform();
        Assert.That(camera.Zoom(0.5, new ScreenPoint(0, 0)), Is.True);

        var bitmap = factory.GenerateFrozenBitmap([tile], [], camera.Capture());
        var output = new byte[4 * 4 * 4];
        bitmap.CopyPixels(output, 4 * 4, 0);

        Assert.That(ReadGray(output, 4, 2, 2), Is.EqualTo(41));
    }

    [Test]
    public void InspectionSnapshotFillsMissingMaterialWithOpaquePlaceholder()
    {
        var tiles = SampleImageGenerator.GenerateSet(imageCount: 1, pixelWidth: 32, pixelHeight: 32,
            objectsPerTile: 0, columns: 1);
        try
        {
            var descriptor = tiles[0].CreateBackgroundTileRequest(0).Descriptor;
            using var factory = new ZeroCopyBitmapFactory(35, 33);
            var frame = factory.RenderInspectionSnapshot(tiles, [], new CameraTransform().Capture(),
                new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>(),
                true, false, false, AnnotationBoxRenderMode.Outline, 1, true);
            const int stride = 35 * 4;
            var pixels = new byte[stride * 33];
            frame.CopyPixels(pixels, stride, 0);
            Assert.That(pixels.Skip(31 * stride + 31 * 4).Take(4),
                Is.EqualTo(new byte[] { descriptor.PlaceholderValue, descriptor.PlaceholderValue, descriptor.PlaceholderValue, 255 }));
            Assert.That(pixels.Skip(32 * stride).Take(4), Is.EqualTo(new byte[4]));
        }
        finally
        {
            SampleImageTile.DisposeDefectTemplatePools(tiles);
        }
    }

    [Test]
    public void InspectionSnapshotMatchesResidentCompositionAndSurvivesFactoryReuse()
    {
        var tiles = SampleImageGenerator.GenerateSet(imageCount: 1, pixelWidth: 32, pixelHeight: 32,
            objectsPerTile: 1, columns: 1, defectPoolSize: 1);
        var tile = tiles[0];
        var request = tile.CreateBackgroundTileRequest(0);
        var payload = new BackgroundTilePayload(request, Enumerable.Repeat((byte)77, 1024).ToArray());
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [request.CacheKey] = payload };
        var camera = new CameraTransform().Capture();
        const int width = 31;
        const int stride = width * 4;
        var expected = new byte[stride * 32];
        var actual = new byte[expected.Length];
        BitmapSource first;
        try
        {
            using var factory = new ZeroCopyBitmapFactory(width, 32);
            factory.GenerateFrozenBitmap(tiles, tile.Annotations, camera, resident,
                showAnnotationBoxes: true).CopyPixels(expected, stride, 0);
            first = factory.RenderInspectionSnapshot(tiles, tile.Annotations, camera, resident,
                true, true, true, AnnotationBoxRenderMode.Outline, 1, true);
            factory.RenderInspectionSnapshot([], [], camera, resident, false, false, false,
                AnnotationBoxRenderMode.Outline, 1, true);
            factory.GenerateFrozenBitmap([], [], camera, resident);
        }
        finally
        {
            SampleImageTile.DisposeDefectTemplatePools(tiles);
        }

        Assert.That(first.IsFrozen, Is.True);
        Task.Run(() => first.CopyPixels(actual, stride, 0)).GetAwaiter().GetResult();
        Assert.That(actual, Is.EqualTo(expected));
    }

    [Test]
    public void GenerateFrozenBitmap_UsesMaterializerResidentPayload()
    {
        var tile = new SampleImageTile(
            "material-tile",
            new SpatialBounds(0, 0, 8, 8),
            8,
            8,
            () => Enumerable.Repeat((byte)11, 64).ToArray(),
            []);
        var request = tile.CreateBackgroundTileRequest(0);
        var payload = new BackgroundTilePayload(request, Enumerable.Repeat((byte)77, 64).ToArray());
        using var factory = new ZeroCopyBitmapFactory(4, 4);

        var bitmap = factory.GenerateFrozenBitmap(
            [tile],
            [],
            new CameraTransform().Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload });
        var output = new byte[4 * 4 * 4];
        bitmap.CopyPixels(output, 4 * 4, 0);

        Assert.That(ReadGray(output, 4, 2, 2), Is.EqualTo(77));
    }

    [Test]
    public void AlignedResidentMipExpandsGrayAndAlphaAcrossVectorAndTailPixels()
    {
        const int width = 13;
        var tile = new SampleImageTile("aligned-mip", new SpatialBounds(0, 0, 26, 2),
            26, 2, () => new byte[52], []);
        var gray = Enumerable.Range(0, width).Select(x => (byte)(17 * x)).ToArray();
        var payload = new BackgroundTilePayload(tile.CreateBackgroundTileRequest(1), gray);
        using var factory = new ZeroCopyBitmapFactory(width, 1);
        var frame = factory.RenderMaterialSnapshot([payload.Request.Descriptor],
            new CameraSnapshot(0.5, 0.5, 0, 0),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload });
        var result = new byte[width * 4];
        frame.CopyPixels(result, width * 4, 0);
        Assert.That(result, Is.EqualTo(gray.SelectMany(value => new byte[] { value, value, value, 255 })));
    }

    [Test]
    public void AlignedMipInterpolatesVectorAndTailPixelsWithScalarRounding()
    {
        const int width = 13;
        var tile = new SampleImageTile("blend", new SpatialBounds(0, 0, width * 2, 4),
            width * 2, 4, () => new byte[width * 8], []);
        var gray = new byte[width * 2];
        new Random(117).NextBytes(gray);
        var payload = new BackgroundTilePayload(tile.CreateBackgroundTileRequest(1), gray);
        using var factory = new ZeroCopyBitmapFactory(width, 1);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload };
        var output = new byte[width * 4];
        foreach (var fraction in new[] { 0.125, 0.5, 0.875 })
        {
            var frame = factory.RenderMaterialSnapshot([payload.Request.Descriptor],
                new CameraSnapshot(0.5, 0.5, 0, -fraction), resident);
            frame.CopyPixels(output, output.Length, 0);
            var expected = Enumerable.Range(0, width).SelectMany(x =>
            {
                var value = (byte)(gray[x] + (gray[x + width] - gray[x]) * fraction + 0.5);
                return new byte[] { value, value, value, 255 };
            });
            Assert.That(output, Is.EqualTo(expected));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_InterpolatesResidentMipPayloadAboveZero()
    {
        var tile = new SampleImageTile(
            "interpolated-mip-tile",
            new SpatialBounds(0, 0, 4, 4),
            4,
            4,
            () => Enumerable.Repeat((byte)11, 16).ToArray(),
            []);
        var mipPayload = new BackgroundTilePayload(
            tile.CreateBackgroundTileRequest(1),
            [0, 100, 200, 255]);
        using var factory = new ZeroCopyBitmapFactory(4, 4);

        var bitmap = factory.GenerateFrozenBitmap(
            [tile],
            [],
            new CameraTransform().Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>
            {
                [mipPayload.Request.CacheKey] = mipPayload
            },
            interpolateMinifiedNativePixels: false);
        var output = new byte[4 * 4 * 4];
        bitmap.CopyPixels(output, 4 * 4, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ReadGray(output, 4, 1, 0), Is.EqualTo(25));
            Assert.That(ReadGray(output, 4, 2, 0), Is.EqualTo(75));
            Assert.That(ReadGray(output, 4, 1, 1), Is.EqualTo(72));
        }
    }

    [Test]
    public void MinifiedNativeStripesBlendDuringSubpixelPan()
    {
        byte[] stripes = [0, 0, 255, 255, 0, 0, 255, 255];
        var tile = new SampleImageTile("stripes", new SpatialBounds(0, 0, 2, 4), 2, 4, () => stripes, []);
        var payload = new BackgroundTilePayload(tile.CreateBackgroundTileRequest(0), stripes);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload };
        using var factory = new ZeroCopyBitmapFactory(1, 2);
        var camera = new CameraTransform();
        camera.Zoom(0.75, new ScreenPoint(0, 0));
        int Gray()
        {
            var output = new byte[8];
            factory.GenerateFrozenBitmap([tile], [], camera.Capture(), resident).CopyPixels(output, 4, 0);
            return output[0];
        }

        var first = Gray();
        camera.Pan(0, -0.125);
        Assert.That(first, Is.InRange(40, 45));
        Assert.That(Gray() - first, Is.InRange(40, 45));
    }

    [Test]
    public void MinifiedNativeStripesStayOnPointSamplesWhenBlendIsDisabled()
    {
        byte[] stripes = [0, 0, 255, 255, 0, 0, 255, 255];
        var tile = new SampleImageTile("stripes", new SpatialBounds(0, 0, 2, 4), 2, 4, () => stripes, []);
        var payload = new BackgroundTilePayload(tile.CreateBackgroundTileRequest(0), stripes);
        var resident = new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload> { [payload.Request.CacheKey] = payload };
        using var factory = new ZeroCopyBitmapFactory(1, 2);
        var camera = new CameraTransform();
        camera.Zoom(0.75, new ScreenPoint(0, 0));
        int Gray()
        {
            var output = new byte[8];
            factory.GenerateFrozenBitmap(
                [tile], [], camera.Capture(), resident,
                interpolateMinifiedNativePixels: false).CopyPixels(output, 4, 0);
            return output[0];
        }

        var first = Gray();
        camera.Pan(0, -0.125);
        var afterSubpixelPan = Gray();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(0));
            Assert.That(afterSubpixelPan, Is.EqualTo(first));
        }
    }

    [TestCase(0.5, 0)]
    [TestCase(0.85, -1.2)]
    public void GenerateFrozenBitmap_ComposesAdjacentMipPayloadsLikeOneWidePayload(double scale, double offset)
    {
        var leftTile = new SampleImageTile(
            "left-mip-tile",
            new SpatialBounds(0, 0, 4, 4),
            4,
            4,
            () => Enumerable.Repeat((byte)11, 16).ToArray(),
            []);
        var rightTile = new SampleImageTile(
            "right-mip-tile",
            new SpatialBounds(4, 0, 4, 4),
            4,
            4,
            () => Enumerable.Repeat((byte)11, 16).ToArray(),
            []);
        var leftPayload = new BackgroundTilePayload(leftTile.CreateBackgroundTileRequest(1), [0, 10, 20, 30]);
        var rightPayload = new BackgroundTilePayload(rightTile.CreateBackgroundTileRequest(1), [40, 50, 60, 70]);
        var wideTile = new SampleImageTile(
            "wide-mip-tile",
            new SpatialBounds(0, 0, 8, 4),
            8,
            4,
            () => Enumerable.Repeat((byte)11, 32).ToArray(),
            []);
        var widePayload = new BackgroundTilePayload(wideTile.CreateBackgroundTileRequest(1), [0, 10, 40, 50, 20, 30, 60, 70]);
        var camera = new CameraTransform();
        Assert.That(camera.Zoom(scale, new ScreenPoint(0, 0)), Is.True);

        camera.Pan(offset, 0);
        using var tiledFactory = new ZeroCopyBitmapFactory(4, 2);
        var tiledBitmap = tiledFactory.GenerateFrozenBitmap(
            [leftTile, rightTile],
            [],
            camera.Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>
            {
                [leftPayload.Request.CacheKey] = leftPayload,
                [rightPayload.Request.CacheKey] = rightPayload
            });
        var tiledPixels = new byte[4 * 2 * 4];
        tiledBitmap.CopyPixels(tiledPixels, 4 * 4, 0);

        using var wideFactory = new ZeroCopyBitmapFactory(4, 2);
        var wideBitmap = wideFactory.GenerateFrozenBitmap(
            [wideTile],
            [],
            camera.Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>
            {
                [widePayload.Request.CacheKey] = widePayload
            });
        var widePixels = new byte[4 * 2 * 4];
        wideBitmap.CopyPixels(widePixels, 4 * 4, 0);

        Assert.That(tiledPixels, Is.EqualTo(widePixels));
    }

    [Test]
    public void GenerateFrozenBitmap_SeparatesResidentPayloadsWithCollidingTileIds()
    {
        var firstTile = new SampleImageTile(
            "same-id",
            new SpatialBounds(0, 0, 1, 1),
            1,
            1,
            () => [11],
            []);
        var secondTile = new SampleImageTile(
            "same-id",
            new SpatialBounds(1, 0, 1, 1),
            1,
            1,
            () => [22],
            []);
        var firstPayload = new BackgroundTilePayload(firstTile.CreateBackgroundTileRequest(0), [33]);
        secondTile.ResetImageCache();
        var secondPayload = new BackgroundTilePayload(secondTile.CreateBackgroundTileRequest(0), [77]);
        using var factory = new ZeroCopyBitmapFactory(2, 1);

        var bitmap = factory.GenerateFrozenBitmap(
            [firstTile, secondTile],
            [],
            new CameraTransform().Capture(),
            new Dictionary<BackgroundTileCacheKey, BackgroundTilePayload>
            {
                [firstPayload.Request.CacheKey] = firstPayload,
                [secondPayload.Request.CacheKey] = secondPayload
            });
        var output = new byte[2 * 4];
        bitmap.CopyPixels(output, 2 * 4, 0);

        Assert.Multiple(() =>
        {
            Assert.That(ReadGray(output, 2, 0, 0), Is.EqualTo(33));
            Assert.That(ReadGray(output, 2, 1, 0), Is.EqualTo(77));
        });
    }

    [Test]
    public void GenerateFrozenBitmap_RendersDefectPayloadUnalteredOutsideLogicalBounds()
    {
        // ICW-321: the display value comes from DefectPixels via the sampler.
        // The GDI+ DefectBitmap source read was dead and is removed; the pixel
        // payload is the single defect-content source.
        var annotation = new SampleAnnotation(
            "annotation",
            "tile",
            "object",
            new SpatialBounds(10, 10, 2, 2),
            new Bgra32Color(0, 0, 255, 255),
            "Scratch",
            () => new Dictionary<string, object>(),
            4,
            4,
            Enumerable.Repeat((byte)150, 16).ToArray());
        using var factory = new ZeroCopyBitmapFactory(24, 24);

        var bitmap = factory.GenerateFrozenBitmap([], [annotation], new CameraTransform().Capture());
        var pixels = new byte[24 * 24 * 4];
        bitmap.CopyPixels(pixels, 24 * 4, 0);
        var outsideLogicalBoundsOffset = ((9 * 24) + 9) * 4;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pixels[outsideLogicalBoundsOffset], Is.EqualTo(150));
            Assert.That(pixels[outsideLogicalBoundsOffset + 1], Is.EqualTo(150));
            Assert.That(pixels[outsideLogicalBoundsOffset + 2], Is.EqualTo(150));
            Assert.That(pixels[outsideLogicalBoundsOffset + 3], Is.EqualTo(255));
        }
    }

    [Test]
    public void GenerateFrozenBitmap_UsesSameLastWinsDefectValueAsSampler()
    {
        var annotations = new[]
        {
            CreateDefectAnnotation("first", 20),
            CreateDefectAnnotation("second", 80)
        };
        using var factory = new ZeroCopyBitmapFactory(4, 4);

        var bitmap = factory.GenerateFrozenBitmap([], annotations, new CameraTransform().Capture());
        var pixels = new byte[4 * 4 * 4];
        bitmap.CopyPixels(pixels, 4 * 4, 0);

        var expected = DefectOverlaySampler.ResolveDisplayValue(
            0,
            annotations,
            1,
            1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(expected, Is.EqualTo(80));
            Assert.That(ReadGray(pixels, 4, 1, 1), Is.EqualTo(expected));
        }
    }

    private static byte ReadGray(byte[] pixels, int width, int x, int y)
    {
        return pixels[((y * width) + x) * 4];
    }

    private static SampleAnnotation CreateDefectAnnotation(string id, byte value)
    {
        return new SampleAnnotation(
            id,
            "tile",
            id,
            new SpatialBounds(0, 0, 4, 4),
            new Bgra32Color(0, 0, 255, 255),
            "Scratch",
            () => new Dictionary<string, object>(),
            2,
            2,
            [value, value, value, value]);
    }
}
