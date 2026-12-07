using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Tests;

[TestFixture]
public class SampleImageGeneratorTests
{
    [Test]
    public void DefectClassCatalog_ContainsCanonicalWeightedPalette()
    {
        var definitions = DefectClassCatalog.Definitions;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(definitions, Has.Count.EqualTo(16));
            Assert.That(definitions.Select(item => item.Name).Distinct().ToArray(), Has.Length.EqualTo(16));
            Assert.That(definitions.Sum(item => item.FrequencyPercent), Is.EqualTo(100.0));
            Assert.That(definitions.Select(item => item.Color).Distinct().ToArray(), Has.Length.EqualTo(16));
            Assert.That(definitions.Single(item => item.Name == "Stains / Patches").FrequencyPercent, Is.EqualTo(25.0));
            Assert.That(definitions.Single(item => item.Name == "Seams").FrequencyPercent, Is.EqualTo(0.5));
            Assert.That(definitions.Single(item => item.Name == "Cracks").Severity, Is.EqualTo(DefectSeverity.Critical));
        }
    }

    [Test]
    public void DefectClassCatalog_Select_UsesDeterministicFrequencyWeights()
    {
        var random = new SampleImageGenerator.DeterministicRandom(1729);
        var counts = DefectClassCatalog.Definitions.ToDictionary(item => item.Name, _ => 0);
        const int sampleCount = 200_000;

        for (var index = 0; index < sampleCount; index++)
        {
            counts[DefectClassCatalog.Select(ref random).Name]++;
        }

        foreach (var definition in DefectClassCatalog.Definitions)
        {
            var observedPercent = counts[definition.Name] * 100.0 / sampleCount;
            Assert.That(observedPercent, Is.EqualTo(definition.FrequencyPercent).Within(0.35), definition.Name);
        }
    }

    [Test]
    public void GenerateSet_UsesCanonicalDefectClassesDeterministically()
    {
        var first = SampleImageGenerator.GenerateSet(4, 1024, 1024, objectsPerTile: 32, columns: 2, rows: 2, seed: 1729);
        var second = SampleImageGenerator.GenerateSet(4, 1024, 1024, objectsPerTile: 32, columns: 2, rows: 2, seed: 1729);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first.SelectMany(tile => tile.Annotations).Select(item => item.Classification),
                Is.EqualTo(second.SelectMany(tile => tile.Annotations).Select(item => item.Classification)));
            var annotations = first.SelectMany(tile => tile.Annotations).ToArray();
            var knownClasses = DefectClassCatalog.Definitions.Select(item => item.Name).ToHashSet();
            Assert.That(annotations.All(item => knownClasses.Contains(item.Classification)), Is.True);
            Assert.That(annotations.Select(item => item.Color).Distinct().ToArray(), Has.Length.GreaterThan(1));
        }
    }

    [Test]
    public void GenerateSet_CreatesDeterministicTiledImagesAndAnnotations()
    {
        var first = SampleImageGenerator.GenerateSet(2, 64, 32, 128, 8, objectsPerTile: 3, columns: 2, seed: 42);
        var second = SampleImageGenerator.GenerateSet(2, 64, 32, 128, 8, objectsPerTile: 3, columns: 2, seed: 42);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Has.Count.EqualTo(2));
            Assert.That(first[0].Pixels, Is.EqualTo(second[0].Pixels));
            Assert.That(first[0].Pixels.Distinct().Count(), Is.GreaterThan(1));
            Assert.That(first[0].Annotations, Has.Count.EqualTo(3));
            Assert.That(first[0].Annotations.Select(item => item.Id),
                Is.EqualTo(second[0].Annotations.Select(item => item.Id)));
            Assert.That(first[0].Annotations[0].DefectPixels,
                Is.EqualTo(second[0].Annotations[0].DefectPixels));
            Assert.That(first[1].Bounds.X, Is.EqualTo(64));
        }
    }

    [Test]
    public void GenerateSet_CanDisableTileLabelsForNativeAndMipPayloads()
    {
        var tile = SampleImageGenerator.GenerateSet(
            1,
            64,
            32,
            targetValue: 128,
            noise: 0,
            objectsPerTile: 0,
            circleCount: 0,
            showTileLabels: false)[0];

        Assert.That(tile.Pixels, Has.All.EqualTo((byte)128));
        Assert.That(tile.TryGetPixelsNonBlocking(2, out var mipPixels), Is.True);
        Assert.That(mipPixels, Has.All.EqualTo((byte)128));
    }

    [Test]
    public async Task GenerateSet_UsesIndependentDeterministicStreamsDuringParallelTileGeneration()
    {
        var serialTiles = SampleImageGenerator.GenerateSet(8, 128, 64, objectsPerTile: 0, seed: 42);
        var serialPixels = serialTiles.Select(tile => tile.Pixels).ToArray();

        var parallelTiles = SampleImageGenerator.GenerateSet(8, 128, 64, objectsPerTile: 0, seed: 42);
        var parallelPixels = await Task.WhenAll(parallelTiles.Select(tile => Task.Run(() => tile.Pixels)));

        Assert.That(parallelPixels, Is.EqualTo(serialPixels));
    }

    [Test]
    public void GenerateSet_CreatesDefaultLayoutWithoutGeneratingImages()
    {
        var tiles = SampleImageGenerator.GenerateSet(objectsPerTile: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tiles, Has.Count.EqualTo(64));
            Assert.That(tiles, Has.All.Property(nameof(SampleImageTile.IsImageGenerated)).False);
            Assert.That(tiles[0].PixelWidth, Is.EqualTo(8192));
            Assert.That(tiles[0].PixelHeight, Is.EqualTo(4096));
            Assert.That(tiles[0].Annotations[0].DefectPixelWidth, Is.GreaterThan(0));
            Assert.That(tiles[0].Annotations[0].DefectPixelHeight, Is.GreaterThan(0));
            Assert.That(tiles[1].Bounds.X, Is.EqualTo(8192));
            Assert.That(tiles[1].Bounds.Y, Is.EqualTo(0));
            Assert.That(tiles[2].Bounds.X, Is.EqualTo(0));
            Assert.That(tiles[2].Bounds.Y, Is.EqualTo(4096));
            Assert.That(tiles[63].Bounds.X, Is.EqualTo(8192));
            Assert.That(tiles[63].Bounds.Y, Is.EqualTo(126976));
            Assert.That(tiles.Sum(tile => tile.Annotations.Count), Is.EqualTo(64));
        }
    }

    [Test]
    public void GenerateSet_UsesConfiguredTilePixelDimensions()
    {
        var tiles = SampleImageGenerator.GenerateSet(
            imageCount: 2,
            pixelWidth: 512,
            pixelHeight: 256,
            columns: 2,
            rows: 1,
            objectsPerTile: 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tiles, Has.Count.EqualTo(2));
            Assert.That(tiles, Has.All.Property(nameof(SampleImageTile.PixelWidth)).EqualTo(512));
            Assert.That(tiles, Has.All.Property(nameof(SampleImageTile.PixelHeight)).EqualTo(256));
            Assert.That(tiles[1].Bounds.X, Is.EqualTo(512));
        }
    }

    [Test]
    public void GenerateSet_RejectsTileCountAboveMaximum()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() =>
            SampleImageGenerator.GenerateSet(
                imageCount: 7 * CanvasUserSettings.MaxTileRows,
                pixelWidth: 1,
                pixelHeight: 1,
                columns: 7,
                rows: CanvasUserSettings.MaxTileRows,
                objectsPerTile: 0,
                defectPoolSize: 1));

        Assert.That(exception!.ParamName, Is.EqualTo("imageCount"));
    }

    [Test]
    public void GenerateSet_RejectsTileAxesOutsideConfiguredBounds()
    {
        var tooManyColumns = new GeneratorOptions(
            ImageCount: 33,
            Columns: 33,
            Rows: 1,
            DefectPoolSize: 1);
        var tooManyRows = new GeneratorOptions(
            ImageCount: 65_537,
            Columns: 1,
            Rows: 65_537,
            DefectPoolSize: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => SampleImageGenerator.GenerateSet(tooManyColumns));
            Assert.Throws<ArgumentOutOfRangeException>(() => SampleImageGenerator.GenerateSet(tooManyRows));
        }
    }

    [Test]
    public void TileCacheBudget_DefaultCapacity_AcceptsDefaultTileCost()
    {
        var cacheBudget = new TileCacheBudget(TileCacheBudget.DefaultMaxBytes);
        var defaultTileCost = checked(SampleImageGenerator.DefaultPixelWidth * SampleImageGenerator.DefaultPixelHeight);
        var defaultBudget = TileCacheBudget.DefaultMaxBytes;
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 0)[0];
        var key = new BackgroundTileCacheKey("synthetic", tile.Id, tile.CurrentGenerationEpoch, 0);
        var bytes = checked((long)tile.PixelWidth * tile.PixelHeight);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(defaultBudget, Is.GreaterThanOrEqualTo((long)defaultTileCost));
            Assert.That(cacheBudget.TryReserve(tile, key, bytes), Is.Not.Null);
        }
    }

    [Test]
    public void TileCacheBudget_RejectsNewTileWhenCapacityIsReservedByPinnedTiles()
    {
        var tiles = SampleImageGenerator.GenerateSet(2, 64, 32, objectsPerTile: 0);
        var firstBytes = checked((long)tiles[0].PixelWidth * tiles[0].PixelHeight);
        var secondBytes = checked((long)tiles[1].PixelWidth * tiles[1].PixelHeight);
        var firstKey = new BackgroundTileCacheKey("synthetic", tiles[0].Id, tiles[0].CurrentGenerationEpoch, 0);
        var secondKey = new BackgroundTileCacheKey("synthetic", tiles[1].Id, tiles[1].CurrentGenerationEpoch, 0);
        var cacheBudget = new TileCacheBudget(firstBytes);
        cacheBudget.SetPinnedTiles([tiles[0]]);

        ICacheReservation? firstReservation = null;
        using (Assert.EnterMultipleScope())
        {
            firstReservation = cacheBudget.TryReserve(tiles[0], firstKey, firstBytes);
            Assert.That(firstReservation, Is.Not.Null);
            Assert.That(cacheBudget.TryReserve(tiles[1], secondKey, secondBytes), Is.Null);
            Assert.That(cacheBudget.ResidentTileCount, Is.EqualTo(1));
            Assert.That(cacheBudget.UsedBytes, Is.EqualTo(firstBytes));
        }

        firstReservation?.Dispose();
    }

    [Test]
    public void Tile_ShouldSkipGenerationWhenViewportSizeFallsBelowThreshold()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 0)[0];
        var smallCamera = new CameraSnapshot(0.25, 0.25, 0, 0);
        var largeCamera = new CameraSnapshot(4, 4, 0, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.ShouldGenerateForPixelSize(smallCamera, 64), Is.False);
            Assert.That(tile.ShouldGenerateForPixelSize(largeCamera, 64), Is.True);
            Assert.That(tile.ShouldGenerateForPixelSize(largeCamera, 0), Is.True);
        }
    }

    [Test]
    public void Pixels_AreGeneratedOnceOnFirstAccess()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 0)[0];

        var first = tile.Pixels;
        var second = tile.Pixels;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tile.IsImageGenerated, Is.True);
            Assert.That(second, Is.SameAs(first));
            Assert.That(first, Has.Length.EqualTo(64 * 32));
        }
    }

    [Test]
    public void AnnotationDefectPixels_AreGeneratedForObjectPatch()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 1)[0];
        var annotation = tile.Annotations[0];

        using (Assert.EnterMultipleScope())
        {
            Assert.That(annotation.DefectPixels, Has.Length.EqualTo(annotation.DefectPixelWidth * annotation.DefectPixelHeight));
            Assert.That(annotation.DefectPixels.Any(value => value > 0), Is.True);
        }
    }

    [Test]
    public void TryGetPixelValue_ReturnsTileSampleForWorldCoordinate()
    {
        // A blocked native factory keeps generation in flight during the
        // assertions, so the placeholder value is returned deterministically.
        // Without the block, generation can complete before the fallback check
        // and return a real noise pixel, which races the expected value.
        var releaseGeneration = new ManualResetEventSlim(false);
        var tile = new SampleImageTile(
            "tile-pixel-sample",
            new SpatialBounds(0, 0, 64, 32),
            64,
            32,
            () =>
            {
                releaseGeneration.Wait();
                return Enumerable.Repeat((byte)200, 64 * 32).ToArray();
            },
            []);

        try
        {
            var inside = tile.TryGetPixelValue(tile.Bounds.X + 10, tile.Bounds.Y + 5, out var insideValue);
            var outside = tile.TryGetPixelValue(tile.Bounds.Right, tile.Bounds.Bottom, out _);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(inside, Is.True);
                Assert.That(insideValue, Is.EqualTo((byte)128));
                Assert.That(outside, Is.False);
            }
        }
        finally
        {
            releaseGeneration.Set();
        }
    }

    [Test]
    public void GenerateSet_ValidatesEachParameterWithAccurateName()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(
                () => SampleImageGenerator.GenerateSet(pixelWidth: 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("pixelWidth"));
            Assert.That(
                () => SampleImageGenerator.GenerateSet(pixelHeight: 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("pixelHeight"));
            Assert.That(
                () => SampleImageGenerator.GenerateSet(objectsPerTile: -1),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("objectsPerTile"));
            Assert.That(
                () => SampleImageGenerator.GenerateSet(columns: 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("columns"));
            Assert.That(
                () => SampleImageGenerator.GenerateSet(defectPoolSize: 0),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("defectPoolSize"));
            Assert.That(
                () => SampleImageGenerator.GenerateSet(objectsPerTile: SampleImageGenerator.MaxObjectsPerTile + 1),
                Throws.TypeOf<ArgumentOutOfRangeException>().With.Property(nameof(ArgumentOutOfRangeException.ParamName)).EqualTo("objectsPerTile"));
        }
    }

    [Test]
    public void GenerateSet_RequiresImageCountToMatchExplicitRows()
    {
        var exception = Assert.Throws<ArgumentException>(
            () => SampleImageGenerator.GenerateSet(imageCount: 3, columns: 2, rows: 2, objectsPerTile: 0));

        Assert.That(exception!.ParamName, Is.EqualTo("imageCount"));
    }

    [Test]
    public void GenerateSet_UsesExplicitRowsAndColumnsForTileCount()
    {
        var tiles = SampleImageGenerator.GenerateSet(imageCount: 6, columns: 2, rows: 3, objectsPerTile: 0);

        Assert.That(tiles, Has.Count.EqualTo(6));
    }

    [Test]
    public void GenerateSet_ProducesBackgroundNoiseAndSmallDefectCircles()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, targetValue: 128, noise: 8, objectsPerTile: 0, seed: 42)[0];
        var pixels = tile.Pixels;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pixels.Distinct().Count(), Is.GreaterThan(3), "Background tiles should include visible variation rather than a uniform fill.");
            Assert.That(pixels.Any(value => value < 110), Is.True, "Background tiles should contain darker defect-like circles near the target gray.");
            Assert.That(pixels.Any(value => value > 140), Is.True, "Background tiles should contain brighter noise variation.");
        }
    }

    [Test]
    public void GenerateMonochromePixels_AppliesDeterministicOffsetToEveryPixel()
    {
        var pixels = SampleImageGenerator.GenerateMonochromeMipPixels(32, 32, 128, 8, seed: 42, circleCount: 0, SampleImageGenerator.NoiseSettings.Default);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(pixels, Has.Length.EqualTo(32 * 32));
            Assert.That(pixels.Distinct().Count(), Is.GreaterThan(3));
            Assert.That(pixels.Count(value => value != 128), Is.GreaterThan(32 * 32 / 2));
        }
    }

    [Test]
    public void GenerateMonochromePixels_IsStableForTheSameSeed()
    {
        var first = SampleImageGenerator.GenerateMonochromeMipPixels(32, 32, 128, 8, seed: 42, circleCount: 0, SampleImageGenerator.NoiseSettings.Default);
        var second = SampleImageGenerator.GenerateMonochromeMipPixels(32, 32, 128, 8, seed: 42, circleCount: 0, SampleImageGenerator.NoiseSettings.Default);

        Assert.That(second, Is.EqualTo(first));
    }

    [Test]
    public void GenerateMonochromePixels_ClampsNoiseAmplitudeTo128()
    {
        var settings = SampleImageGenerator.NoiseSettings.Default;
        var atMaximum = SampleImageGenerator.GenerateMonochromeMipPixels(32, 32, 128, 128, seed: 42, circleCount: 0, settings);
        var aboveMaximum = SampleImageGenerator.GenerateMonochromeMipPixels(32, 32, 128, byte.MaxValue, seed: 42, circleCount: 0, settings);

        Assert.That(aboveMaximum, Is.EqualTo(atMaximum));
    }

    [Test]
    public void GenerateSet_UsesWorldspaceOriginsForDeterministicTileVariation()
    {
        var firstSet = SampleImageGenerator.GenerateSet(2, 32, 32, targetValue: 128, noise: 8, objectsPerTile: 0, columns: 2, rows: 1, seed: 42);
        var secondSet = SampleImageGenerator.GenerateSet(2, 32, 32, targetValue: 128, noise: 8, objectsPerTile: 0, columns: 2, rows: 1, seed: 42);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstSet[0].Pixels, Is.EqualTo(secondSet[0].Pixels));
            Assert.That(firstSet[1].Pixels, Is.Not.EqualTo(firstSet[0].Pixels));
        }
    }

    [Test]
    public void GenerateSet_BackgroundNoiseMatchesOneContinuousWorldspaceField()
    {
        const int tileWidth = 32;
        const int tileHeight = 16;
        const int seed = 42;
        var tiles = SampleImageGenerator.GenerateSet(
            imageCount: 4,
            pixelWidth: tileWidth,
            pixelHeight: tileHeight,
            targetValue: 128,
            noise: 8,
            objectsPerTile: 0,
            columns: 2,
            rows: 2,
            seed: seed,
            circleCount: 0,
            showTileLabels: false);
        var reference = SampleImageGenerator.GenerateMonochromeMipPixels(
            tileWidth * 2,
            tileHeight * 2,
            128,
            8,
            mipLevel: 0,
            seed: seed,
            circleCount: 0,
            noiseSettings: new SampleImageGenerator.NoiseSettings(1, 5, 2.5, 0.6, 1.0));

        for (var tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
        {
            var tileX = (tileIndex % 2) * tileWidth;
            var tileY = (tileIndex / 2) * tileHeight;
            var expected = new byte[tileWidth * tileHeight];
            for (var row = 0; row < tileHeight; row++)
            {
                Array.Copy(reference, ((tileY + row) * tileWidth * 2) + tileX, expected, row * tileWidth, tileWidth);
            }

            Assert.That(tiles[tileIndex].Pixels, Is.EqualTo(expected), $"Tile {tileIndex} does not match the continuous world-space field.");
        }
    }

    [Test]
    public async Task GenerateSet_BackgroundNoiseMipsMatchOneContinuousWorldspaceField()
    {
        const int tileWidth = 32;
        const int tileHeight = 16;
        const int seed = 42;
        var tiles = SampleImageGenerator.GenerateSet(
            imageCount: 4,
            pixelWidth: tileWidth,
            pixelHeight: tileHeight,
            targetValue: 128,
            noise: 8,
            objectsPerTile: 0,
            columns: 2,
            rows: 2,
            seed: seed,
            circleCount: 0,
            showTileLabels: false);
        var reference = SampleImageGenerator.GenerateMonochromeMipPixels(
            tileWidth * 2,
            tileHeight * 2,
            128,
            8,
            mipLevel: 1,
            seed: seed,
            circleCount: 0,
            noiseSettings: new SampleImageGenerator.NoiseSettings(1, 5, 2.5, 0.6, 1.0));

        var source = new SampleImageTileSource();
        source.SetTiles(tiles);
        for (var tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
        {
            var mipPayload = await source.ResolveAsync(tiles[tileIndex].CreateBackgroundTileRequest(1));
            var mipPixels = mipPayload.Pixels;
            var mipWidth = (tileWidth + 1) / 2;
            var mipHeight = (tileHeight + 1) / 2;
            var expected = new byte[mipWidth * mipHeight];
            for (var row = 0; row < mipHeight; row++)
            {
                Array.Copy(reference, ((tileIndex / 2 * mipHeight + row) * mipWidth * 2) + (tileIndex % 2 * mipWidth), expected, row * mipWidth, mipWidth);
            }

            Assert.That(mipPixels, Is.EqualTo(expected), $"Mip payload for tile {tileIndex} does not match the continuous world-space field.");
        }
    }

    [Test]
    public void GenerateSet_HighAmplitudeBordersMatchTheContinuousWorldspaceField()
    {
        const int tileWidth = 48;
        const int tileHeight = 40;
        const int columns = 2;
        const int rows = 2;
        const int seed = 8127;
            var noiseSettings = new SampleImageGenerator.NoiseSettings(32.0, 6, 2.25, 0.72, 3.0);
        var tiles = SampleImageGenerator.GenerateSet(
            imageCount: columns * rows,
            pixelWidth: tileWidth,
            pixelHeight: tileHeight,
            targetValue: 128,
            noise: 16,
            objectsPerTile: 0,
            columns: columns,
            rows: rows,
            seed: seed,
            circleCount: 0,
            showTileLabels: false,
            noiseScale: noiseSettings.Scale,
            noiseOctaves: noiseSettings.Octaves,
            noiseLacunarity: noiseSettings.Lacunarity,
            noiseGain: noiseSettings.Gain,
            noiseAmplitude: noiseSettings.Amplitude);
        var mismatches = new List<string>();
        for (var tileIndex = 0; tileIndex < tiles.Count; tileIndex++)
        {
            var tileX = (tileIndex % columns) * tileWidth;
            var tileY = (tileIndex / columns) * tileHeight;
            var expected = SampleImageGenerator.GenerateMonochromeMipPixels(
                tileWidth,
                tileHeight,
                128,
                16,
                mipLevel: 0,
                seed: seed,
                circleCount: 0,
                noiseSettings: noiseSettings,
                worldOriginX: tileX,
                worldOriginY: tileY);
            for (var row = 0; row < tileHeight; row++)
            {
                for (var column = 0; column < tileWidth; column++)
                {
                    var actual = tiles[tileIndex].Pixels[(row * tileWidth) + column];
                        if (actual != expected[(row * tileWidth) + column])
                    {
                            mismatches.Add($"tile={tileIndex}, x={column}, y={row}, actual={actual}, expected={expected[(row * tileWidth) + column]}");
                    }
                }
            }
        }

        Assert.That(mismatches, Is.Empty, string.Join(Environment.NewLine, mismatches.Take(12)));

        var verticalSeamDifferences = Enumerable.Range(0, tileHeight)
            .Select(row => Math.Abs(tiles[0].Pixels[(row * tileWidth) + (tileWidth - 1)] - tiles[1].Pixels[row * tileWidth]))
            .ToArray();
        var horizontalSeamDifferences = Enumerable.Range(0, tileWidth)
            .Select(column => Math.Abs(tiles[0].Pixels[((tileHeight - 1) * tileWidth) + column] - tiles[2].Pixels[column]))
            .ToArray();
        var interiorDifferences = tiles
            .SelectMany(tile => Enumerable.Range(0, tileHeight)
                .SelectMany(row => Enumerable.Range(0, tileWidth - 1)
                    .Select(column => Math.Abs(tile.Pixels[(row * tileWidth) + column] - tile.Pixels[(row * tileWidth) + column + 1]))))
            .OrderBy(value => value)
            .ToArray();
        var interiorReference = interiorDifferences[(int)(interiorDifferences.Length * 0.9)];
        var verticalSeamReference = verticalSeamDifferences.OrderBy(value => value).ElementAt((int)(verticalSeamDifferences.Length * 0.9));
        var horizontalSeamReference = horizontalSeamDifferences.OrderBy(value => value).ElementAt((int)(horizontalSeamDifferences.Length * 0.9));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(verticalSeamReference, Is.LessThanOrEqualTo(interiorReference + 24), "Vertical border samples contain a major discontinuity.");
            Assert.That(horizontalSeamReference, Is.LessThanOrEqualTo(interiorReference + 24), "Horizontal border samples contain a major discontinuity.");
        }
    }

    [Test]
    public void GenerateSet_RespectsConfiguredNoiseAndCircleCount()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, targetValue: 128, noise: 0, objectsPerTile: 0, seed: 42, circleCount: 0)[0];
        var pixels = tile.Pixels;

        Assert.That(pixels, Has.All.EqualTo(128));
    }

    [Test]
    public void AnnotationFeatureDisplayItems_ExposeReadableRows()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 1, seed: 42)[0];
        var annotation = tile.Annotations[0];

        var rows = annotation.GetFeatureDisplayItems();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(rows.Select(item => item.Name), Has.Member("Confidence"));
            Assert.That(rows.Select(item => item.Name), Has.Member("Severity"));
            Assert.That(annotation.Metrics.Confidence, Is.InRange(0.75, 0.999));
            Assert.That(annotation.Metrics.Severity, Is.InRange(0, 1));
            // Values are readable plain-double strings, not percents (ICW-206).
            Assert.That(rows.All(item => !string.IsNullOrWhiteSpace(item.Value)), Is.True);
        }
    }

    [Test]
    public void AnnotationTryGetDefectValue_ReturnsDetailSampleForWorldCoordinate()
    {
        var tile = SampleImageGenerator.GenerateSet(1, 64, 32, objectsPerTile: 1, seed: 42)[0];
        var annotation = tile.Annotations[0];

        var inside = annotation.TryGetDefectValue(annotation.Bounds.X + (annotation.Bounds.Width / 2), annotation.Bounds.Y + (annotation.Bounds.Height / 2), out var insideValue);
        var outside = annotation.TryGetDefectValue(annotation.Bounds.Right + 1, annotation.Bounds.Bottom + 1, out _);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(inside, Is.True);
            Assert.That(insideValue, Is.InRange((byte)0, byte.MaxValue));
            Assert.That(outside, Is.False);
        }
    }

    [Test]
    public void BackgroundTileMipPolicy_UsesCanonicalCeilingDimensionsAcrossLevelsZeroThroughEight()
    {
        var dimensions = Enumerable.Range(0, BackgroundTileMipPolicy.MaxMipLevel + 1)
            .Select(level => BackgroundTileMipPolicy.GetDimensions(9, 5, level))
            .ToArray();

        Assert.That(dimensions, Is.EqualTo(new[]
        {
            (9, 5),
            (5, 3),
            (3, 2),
            (2, 1),
            (1, 1),
            (1, 1),
            (1, 1),
            (1, 1),
            (1, 1)
        }));
    }

    [Test]
    public void BackgroundTileMipPolicy_UsesWeightedLodForAnisotropicCamera()
    {
        var camera = new CameraSnapshot(0.25, 2.0, 0, 0);

        Assert.That(BackgroundTileMipPolicy.SelectMipLevel(camera), Is.EqualTo(1));
    }

    [Test]
    public void BackgroundTileMipPolicy_ClampsZoomedOutCameraAtLevelEight()
    {
        var camera = new CameraSnapshot(1.0 / 1024.0, 1.0 / 1024.0, 0, 0);

        Assert.That(BackgroundTileMipPolicy.SelectMipLevel(camera), Is.EqualTo(8));
    }

    [Test]
    public void BackgroundTilePayload_RejectsNonCanonicalPixelCount()
    {
        var descriptor = new BackgroundTileDescriptor(
            "synthetic",
            "tile-1",
            4,
            new SpatialBounds(0, 0, 9, 5),
            9,
            5);
        var request = new BackgroundTileRequest(descriptor, 1);

        Assert.That(
            () => new BackgroundTilePayload(request, new byte[9 * 5]),
            Throws.ArgumentException);
    }

    [Test]
    public void BackgroundTileRequest_CacheKeyIncludesSourceRevisionAndMip()
    {
        var descriptor = new BackgroundTileDescriptor(
            "source-a",
            "tile-1",
            8,
            new SpatialBounds(0, 0, 4, 4),
            4,
            4);
        var request = new BackgroundTileRequest(descriptor, 2);

        Assert.That(request.CacheKey, Is.EqualTo(new BackgroundTileCacheKey("source-a", "tile-1", 8, 2)));
    }

    [Test]
    public void GenerateMonochromeMipPixels_IsDeterministicAndUsesCanonicalDimensions()
    {
        var first = SampleImageGenerator.GenerateMonochromeMipPixels(17, 9, 128, 8, 3, seed: 1729, circleCount: 2);
        var second = SampleImageGenerator.GenerateMonochromeMipPixels(17, 9, 128, 8, 3, seed: 1729, circleCount: 2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.EqualTo(second));
            Assert.That(first, Has.Length.EqualTo(3 * 2));
        }
    }

    [Test]
    public void ReduceGray8Box_PreservesRoundingAcrossVectorBlocksAndOddEdges()
    {
        const int width = 67;
        const int height = 5;
        var source = new byte[width * height];
        new Random(173).NextBytes(source);
        var expected = new List<byte>();
        for (var y = 0; y < height; y += 2)
        for (var x = 0; x < width; x += 2)
        {
            var pixels = from row in Enumerable.Range(y, Math.Min(2, height - y))
                         from column in Enumerable.Range(x, Math.Min(2, width - x))
                         select (int)source[row * width + column];
            expected.Add((byte)Math.Round(pixels.Average(), MidpointRounding.AwayFromZero));
        }
        Assert.That(SampleImageGenerator.ReduceGray8Box(source, (width, height), (34, 3)), Is.EqualTo(expected));
    }

    [Test]
    public void ReduceGray8Box_AveragesCoveredTexelsInsteadOfFloorSampling()
    {
        var reduced = SampleImageGenerator.ReduceGray8Box(
            [0, 255, 255, 0],
            (4, 1),
            (2, 1));

        Assert.That(reduced, Is.EqualTo(new byte[] { 128, 128 }));
    }

    [Test]
    public void GenerateMonochromeMipPixels_WithCanceledToken_ThrowsPromptly()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.That(
            () => SampleImageGenerator.GenerateMonochromeMipPixels(
                64, 64, 128, 8, 0, seed: 1729, circleCount: 2,
                cancellationToken: cts.Token),
            Throws.TypeOf<OperationCanceledException>());
    }

    [Test]
    public async Task GenerateMonochromeMipPixels_WithTokenCanceledMidGeneration_StopsWithinBound()
    {
        using var cts = new CancellationTokenSource();
        var generation = Task.Run(() =>
            SampleImageGenerator.GenerateMonochromeMipPixels(
                2048, 2048, 128, 16, 0, seed: 1729, circleCount: 6,
                cancellationToken: cts.Token));

        // Cancel after generation starts so the expensive phases observe the token.
        await Task.Delay(10);
        cts.Cancel();

        Assert.That(
            async () => await generation.WaitAsync(TimeSpan.FromSeconds(2)),
            Throws.TypeOf<OperationCanceledException>());
    }
}
