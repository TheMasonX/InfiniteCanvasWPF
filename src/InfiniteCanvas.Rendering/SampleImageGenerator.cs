using System.Buffers;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using InfiniteCanvas.Core;
#if WINDOWS
using System.Drawing;
using System.Drawing.Imaging;
#endif


namespace InfiniteCanvas.Rendering;

public static class SampleImageGenerator
{
    public const int DefaultPixelWidth = CanvasUserSettings.DefaultTilePixelWidth;
    public const int DefaultPixelHeight = CanvasUserSettings.DefaultTilePixelHeight;
    public const int NoiseBlockSize = 512;
    public const int MaxObjectsPerTile = CanvasUserSettings.MaxObjectsPerTile;

    public sealed class NoiseSettings
    {
        public double Scale { get; set; }
        public int Octaves { get; set; }
        public double Lacunarity { get; set; }
        public double Gain { get; set; }
        public double Amplitude { get; set; }

        public NoiseSettings() { }

        public NoiseSettings(double scale, int octaves, double lacunarity, double gain, double amplitude)
        {
            Scale = scale;
            Octaves = octaves;
            Lacunarity = lacunarity;
            Gain = gain;
            Amplitude = amplitude;
        }

        public static NoiseSettings Default => new NoiseSettings(scale: 1, octaves: 5, lacunarity: 2.5, gain: 0.6, amplitude: 1.0);
    }

    public static IReadOnlyList<DefectClassDefinition> DefectClasses => DefectClassCatalog.Definitions;
        public sealed record DefectTemplate(
        int Width,
        int Height,
        byte[] Pixels
    #if WINDOWS
        , Bitmap Bitmap
    #endif
        ) : IDisposable
        {
        public void Dispose()
        {
    #if WINDOWS
            Bitmap?.Dispose();
    #endif
        }
        }

    // Centralized byte conversion helpers: keep intermediate math in wider types
    // and convert to `byte` only at the pixel-sink boundary.
    private static byte ToByteClamped(int v) => (byte)Math.Clamp(v, 0, 255);
    private static byte ToByteClamped(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);
    private const byte DefectBaseValue = 150;

    public static IReadOnlyList<SampleImageTile> GenerateSet(
        int imageCount = 64,
        int pixelWidth = DefaultPixelWidth,
        int pixelHeight = DefaultPixelHeight,
        byte targetValue = 128,
        byte noise = 8,
        double noiseScale = 1.0,
        int noiseOctaves = 5,
        double noiseLacunarity = 2.5,
        double noiseGain = 0.6,
        double noiseAmplitude = 1.0,
        int objectsPerTile = 16,
        int columns = 2,
        int seed = 1729,
        int? rows = null,
        int defectPoolSize = 64,
        int circleCount = 3,
        bool showTileLabels = true)
    {
        // Preserve original parameter validation so thrown exceptions keep caller-visible parameter names.
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageCount);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelWidth);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(pixelHeight);

        if (!CanvasUserSettings.ValidateObjectsPerTile(objectsPerTile))
        {
            throw new ArgumentOutOfRangeException(nameof(objectsPerTile));
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(columns);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(defectPoolSize);

        if (rows is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rows));
        }

        // Forwarding overload preserved for backward compatibility.
        var options = new GeneratorOptions(
            ImageCount: imageCount,
            PixelWidth: pixelWidth,
            PixelHeight: pixelHeight,
            TargetValue: targetValue,
            Noise: noise,
            NoiseScale: noiseScale,
            NoiseOctaves: noiseOctaves,
            NoiseLacunarity: noiseLacunarity,
            NoiseGain: noiseGain,
            NoiseAmplitude: noiseAmplitude,
            ObjectsPerTile: objectsPerTile,
            Columns: columns,
            Seed: seed,
            Rows: rows,
            DefectPoolSize: defectPoolSize,
            CircleCount: circleCount,
            ShowTileLabels: showTileLabels);

        return GenerateSet(options);
    }

    public static IReadOnlyList<SampleImageTile> GenerateSet(GeneratorOptions options)
    {
        if (options.ImageCount <= 0)
        {
            throw new ArgumentOutOfRangeException("imageCount");
        }

        if (!CanvasUserSettings.ValidateTilePixelDimension(options.PixelWidth))
        {
            throw new ArgumentOutOfRangeException("pixelWidth");
        }

        if (!CanvasUserSettings.ValidateTilePixelDimension(options.PixelHeight))
        {
            throw new ArgumentOutOfRangeException("pixelHeight");
        }

        if (!CanvasUserSettings.ValidateObjectsPerTile(options.ObjectsPerTile))
        {
            throw new ArgumentOutOfRangeException("objectsPerTile");
        }

        if (!CanvasUserSettings.ValidateTileColumns(options.Columns))
        {
            throw new ArgumentOutOfRangeException("columns");
        }

        if (options.DefectPoolSize <= 0)
        {
            throw new ArgumentOutOfRangeException("defectPoolSize");
        }

        if (options.Rows is not null && !CanvasUserSettings.ValidateTileRows(options.Rows.Value))
        {
            throw new ArgumentOutOfRangeException("rows");
        }

        var rowCount = options.Rows ?? Math.Max(1, (int)Math.Ceiling(options.ImageCount / (double)options.Columns));
        if (!CanvasUserSettings.ValidateTileRows(rowCount))
        {
            throw new ArgumentOutOfRangeException("rows");
        }

        var tileCount = checked(options.Columns * rowCount);
        if (options.Rows.HasValue && options.ImageCount != tileCount)
        {
            throw new ArgumentException(
                "imageCount must equal columns multiplied by rows when rows is specified.",
                "imageCount");
        }

        if (!CanvasUserSettings.ValidateTileCount(tileCount))
        {
            throw new ArgumentOutOfRangeException("imageCount");
        }

        var poolSeed = unchecked(options.Seed + 48611);
        var poolRandom = new DeterministicRandom(poolSeed);
        var defectTemplatePool = DefectTemplateFactory.Build(options.DefectPoolSize, poolRandom);

        return GenerateTiles(options, 0, tileCount, defectTemplatePool);
    }

    public static IReadOnlyList<SampleImageTile> GenerateNextRow(GeneratorOptions options, int row, SampleImageTile previous)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(options.Columns);
        return GenerateTiles(options, checked(row * options.Columns), options.Columns,
            previous.DefectTemplatePool ?? throw new ArgumentException("Expected a generated inspection tile.", nameof(previous)));
    }

    private static SampleImageTile[] GenerateTiles(GeneratorOptions options, int firstIndex, int tileCount,
        IReadOnlyList<DefectTemplate> defectTemplatePool)
    {
        var tiles = new SampleImageTile[tileCount];

        for (var i = 0; i < tileCount; i++)
        {
            var tileIndex = checked(firstIndex + i);
            var tileId = $"{options.TileIdPrefix}{tileIndex + 1:D2}";
            var tileX = (tileIndex % options.Columns) * (double)options.PixelWidth;
            var tileY = (tileIndex / options.Columns) * (double)options.PixelHeight;
            var bounds = new SpatialBounds(tileX, tileY, options.PixelWidth, options.PixelHeight);
            var pixelSeed = options.Seed + 3 * tileIndex;
            var annotationSeed = unchecked(options.Seed + (tileIndex * 130363) + 7919);
            var noiseSettings = new NoiseSettings { Scale = options.NoiseScale, Octaves = options.NoiseOctaves, Lacunarity = options.NoiseLacunarity, Gain = options.NoiseGain, Amplitude = options.NoiseAmplitude };
            var annotations = AnnotationGenerator.GenerateAnnotations(
                tileId,
                bounds,
                options.ObjectsPerTile,
                new DeterministicRandom(annotationSeed),
                defectTemplatePool);
            // Synthetic backgrounds are Gray8 by definition; only the circle mask uses GDI+.
            tiles[i] = new SampleImageTile(
                tileId,
                bounds,
                options.PixelWidth,
                options.PixelHeight,
                () => GenerateMonochromeMipPixelsSeeded(options.PixelWidth, options.PixelHeight, options.TargetValue, options.Noise, 0, pixelSeed, options.CircleCount, noiseSettings, (float)bounds.X, (float)bounds.Y, options.ShowTileLabels ? tileId : null, noiseSeed: options.Seed),
                annotations,
                options.TargetValue,
                mipLevel => GenerateMonochromeMipPixelsSeeded(options.PixelWidth, options.PixelHeight, options.TargetValue, options.Noise, mipLevel, pixelSeed, options.CircleCount, noiseSettings, (float)bounds.X, (float)bounds.Y, options.ShowTileLabels ? tileId : null, noiseSeed: options.Seed),
                cancellablePixelFactory: token => GenerateMonochromeMipPixelsSeeded(options.PixelWidth, options.PixelHeight, options.TargetValue, options.Noise, 0, pixelSeed, options.CircleCount, noiseSettings, (float)bounds.X, (float)bounds.Y, options.ShowTileLabels ? tileId : null, token, options.Seed),
                cancellableMipPixelFactory: (mipLevel, token) => GenerateMonochromeMipPixelsSeeded(options.PixelWidth, options.PixelHeight, options.TargetValue, options.Noise, mipLevel, pixelSeed, options.CircleCount, noiseSettings, (float)bounds.X, (float)bounds.Y, options.ShowTileLabels ? tileId : null, token, options.Seed));
            // Attach a reference to the shared defect template pool so eviction paths
            // can dispose platform bitmaps when the tile's images are evicted/regenerated.
            tiles[i].DefectTemplatePool = defectTemplatePool;
        }

        return tiles;
    }

    // Legacy full-resolution entry removed. Use the mip-aware API instead.

    public static byte[] GenerateMonochromeMipPixelsSeeded(
        int nativeWidth,
        int nativeHeight,
        byte targetValue,
        byte noise,
        int mipLevel,
        int seed = 1729,
        int circleCount = 3,
        NoiseSettings? noiseSettings = null,
        float worldOriginX = 0f,
        float worldOriginY = 0f,
        string? tileLabel = null,
        CancellationToken cancellationToken = default,
        int? noiseSeed = null)
    {
        return GenerateMonochromeMipPixels(
            nativeWidth,
            nativeHeight,
            targetValue,
            noise,
            mipLevel,
            seed,
            circleCount,
            noiseSettings,
            worldOriginX,
            worldOriginY,
            tileLabel,
            cancellationToken,
            noiseSeed);
    }

    // Overload that defaults to mip level 0 for callers that omit the mip.
    public static byte[] GenerateMonochromeMipPixelsSeeded(
        int nativeWidth,
        int nativeHeight,
        byte targetValue,
        byte noise,
        int seed = 1729,
        int circleCount = 3,
        NoiseSettings? noiseSettings = null,
        float worldOriginX = 0f,
        float worldOriginY = 0f,
        string? tileLabel = null,
        CancellationToken cancellationToken = default,
        int? noiseSeed = null)
    {
        return GenerateMonochromeMipPixelsSeeded(nativeWidth, nativeHeight, targetValue, noise, 0, seed, circleCount, noiseSettings, worldOriginX, worldOriginY, tileLabel, cancellationToken, noiseSeed);
    }

    public static byte[] GenerateMonochromeMipPixels(
        int nativeWidth,
        int nativeHeight,
        byte targetValue,
        byte noise,
        int mipLevel,
        int seed = 1729,
        int circleCount = 3,
        NoiseSettings? noiseSettings = null,
        float worldOriginX = 0f,
        float worldOriginY = 0f,
        string? tileLabel = null,
        CancellationToken cancellationToken = default,
        int? noiseSeed = null)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (nativeWidth <= 0 || nativeHeight <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(nativeWidth));
        }

        ArgumentOutOfRangeException.ThrowIfNegative(mipLevel);
        var (width, height) = BackgroundTileMipPolicy.GetDimensions(nativeWidth, nativeHeight, mipLevel);
        var pixels = new byte[checked(width * height)];
        if (noise == 0)
        {
            Array.Fill(pixels, targetValue);
        }
        else
        {
            var mipScale = 1 << mipLevel;
            var resolvedNoiseSettings = noiseSettings ?? NoiseSettings.Default;
            var noiseCoordinateScale = Math.Max(0.01f, (float)resolvedNoiseSettings.Scale);
            var stepSize = mipScale / noiseCoordinateScale;
            GenerateNoisePixelsCore(
                pixels,
                width,
                height,
                targetValue,
                noise,
                noiseSeed ?? seed,
                resolvedNoiseSettings,
                worldOriginX / noiseCoordinateScale,
                worldOriginY / noiseCoordinateScale,
                stepSize,
                cancellationToken,
                mipLevel);
        }

        if (circleCount > 0 || !string.IsNullOrWhiteSpace(tileLabel))
        {
            using var measurement = RenderingDiagnostics.MeasureCurrent(RenderingStage.CircleRasterization, mipLevel);
            ApplyMipDetails(pixels, width, height, nativeWidth, nativeHeight, targetValue, circleCount, seed, tileLabel, cancellationToken);
        }

        cancellationToken.ThrowIfCancellationRequested();
        RenderingDiagnostics.RecordCurrent(
            RenderingDiagnosticOutcome.Generated,
            mipLevel,
            sampleCount: pixels.LongLength,
            residentPayloadBytes: pixels.LongLength);
        return pixels;
    }

    private static void ApplyMipDetails(
        byte[] pixels,
        int width,
        int height,
        int nativeWidth,
        int nativeHeight,
        byte targetValue,
        int circleCount,
        int seed,
        string? tileLabel,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var random = new DeterministicRandom(unchecked(seed + 0x2F6E2B1));
        var effectiveCircleCount = Math.Clamp(circleCount, 0, 8);
        var maxRadius = Math.Max(8, Math.Min(nativeWidth, nativeHeight) / 10);
        var scaleX = width / (double)nativeWidth;
        var scaleY = height / (double)nativeHeight;
        var circles = new (float CenterX, float CenterY, float Radius, byte Value)[effectiveCircleCount];
            for (var circleIndex = 0; circleIndex < effectiveCircleCount; circleIndex++)
        {
                cancellationToken.ThrowIfCancellationRequested();
            var centerX = random.Next(0, nativeWidth);
            var centerY = random.Next(0, nativeHeight);
            var radius = random.Next(6, maxRadius + 1);
            var circleValue = ToByteClamped(targetValue - random.Next(10, 34));
            circles[circleIndex] = ((float)(centerX * scaleX), (float)(centerY * scaleY), (float)(radius * Math.Min(scaleX, scaleY)), circleValue);
        }

#if WINDOWS
        ApplyDetailsWithGdiPlus(pixels, width, height, circles, tileLabel, cancellationToken);
#else
        ApplyCirclesWithRasterizer(pixels, width, height, circles, cancellationToken);
#endif
    }

#if WINDOWS
    private static readonly SemaphoreSlim GdiPlusGate = new(1, 1);

    private static void ApplyDetailsWithGdiPlus(
        byte[] pixels,
        int width,
        int height,
        ReadOnlySpan<(float CenterX, float CenterY, float Radius, byte Value)> circles,
        string? tileLabel,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        GdiPlusGate.Wait(cancellationToken);
        try
        {
            using var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(bitmap))
            {
                cancellationToken.ThrowIfCancellationRequested();
                graphics.Clear(Color.Transparent);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                foreach (var circle in circles)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var brush = new SolidBrush(Color.FromArgb(255, circle.Value, circle.Value, circle.Value));
                    graphics.FillEllipse(
                        brush,
                        circle.CenterX - circle.Radius,
                        circle.CenterY - circle.Radius,
                        circle.Radius * 2,
                        circle.Radius * 2);
                }

                if (!string.IsNullOrWhiteSpace(tileLabel))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    using var font = new Font(
                        FontFamily.GenericSansSerif,
                        Math.Max(8f, height / 12f),
                        FontStyle.Regular,
                        GraphicsUnit.Pixel);
                    using var brush = new SolidBrush(Color.FromArgb(255, 16, 16, 16));
                    graphics.DrawString(tileLabel, font, brush, 0f, 0f);
                }
            }

            var bounds = new Rectangle(0, 0, width, height);
            var data = bitmap.LockBits(bounds, ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                unsafe
                {
                    var source = (byte*)data.Scan0;
                    for (var y = 0; y < height; y++)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        var row = source + (y * data.Stride);
                        for (var x = 0; x < width; x++)
                        {
                            var sourceOffset = x * 4;
                            if (row[sourceOffset + 3] == 0)
                            {
                                continue;
                            }

                            var offset = (y * width) + x;
                            pixels[offset] = Math.Min(pixels[offset], row[sourceOffset + 2]);
                        }
                    }
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }
        finally
        {
            GdiPlusGate.Release();
        }
    }
#endif

    private static void ApplyCirclesWithRasterizer(
        byte[] pixels,
        int width,
        int height,
        ReadOnlySpan<(float CenterX, float CenterY, float Radius, byte Value)> circles,
        CancellationToken cancellationToken)
    {
        foreach (var circle in circles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var radiusSquared = circle.Radius * circle.Radius;
            var left = Math.Max(0, (int)Math.Floor(circle.CenterX - circle.Radius));
            var right = Math.Min(width, (int)Math.Ceiling(circle.CenterX + circle.Radius) + 1);
            var top = Math.Max(0, (int)Math.Floor(circle.CenterY - circle.Radius));
            var bottom = Math.Min(height, (int)Math.Ceiling(circle.CenterY + circle.Radius) + 1);
            for (var y = top; y < bottom; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var dy = y - circle.CenterY;
                for (var x = left; x < right; x++)
                {
                    var dx = x - circle.CenterX;
                    if ((dx * dx) + (dy * dy) <= radiusSquared)
                    {
                        var offset = (y * width) + x;
                        pixels[offset] = Math.Min(pixels[offset], circle.Value);
                    }
                }
            }
        }
    }

    public static byte[] ReduceGray8Box(
        ReadOnlySpan<byte> source,
        (int Width, int Height) sourceDimensions,
        (int Width, int Height) destinationDimensions)
    {
        if (source.Length != checked(sourceDimensions.Width * sourceDimensions.Height))
        {
            throw new ArgumentException("Source length does not match its dimensions.", nameof(source));
        }

        var destination = new byte[checked(destinationDimensions.Width * destinationDimensions.Height)];
        var fullColumns = Math.Min(destinationDimensions.Width, sourceDimensions.Width / 2);
        for (var y = 0; y < destinationDimensions.Height; y++)
        {
            var sourceTop = y * 2;
            var x = 0;
            if (Avx2.IsSupported && fullColumns >= 16 && sourceTop + 1 < sourceDimensions.Height)
            {
                var upper = source.Slice(sourceTop * sourceDimensions.Width, fullColumns * 2);
                var lower = source.Slice((sourceTop + 1) * sourceDimensions.Width, fullColumns * 2);
                var ones = Vector256.Create((sbyte)1);
                var rounding = Vector256.Create((short)2);
                for (; x <= fullColumns - 16; x += 16)
                {
                    var a = Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(upper), (nuint)(2 * x));
                    var b = Vector256.LoadUnsafe(ref MemoryMarshal.GetReference(lower), (nuint)(2 * x));
                    var sum = Avx2.Add(Avx2.MultiplyAddAdjacent(a, ones), Avx2.MultiplyAddAdjacent(b, ones));
                    var average = Avx2.ShiftRightLogical(Avx2.Add(sum, rounding).AsUInt16(), 2).AsInt16();
                    Sse2.PackUnsignedSaturate(average.GetLower(), average.GetUpper())
                        .StoreUnsafe(ref destination[y * destinationDimensions.Width + x]);
                }
            }
            for (; x < destinationDimensions.Width; x++)
            {
                var sourceLeft = x * 2;
                var sum = 0;
                var count = 0;
                for (var sourceY = sourceTop; sourceY < Math.Min(sourceTop + 2, sourceDimensions.Height); sourceY++)
                {
                    for (var sourceX = sourceLeft; sourceX < Math.Min(sourceLeft + 2, sourceDimensions.Width); sourceX++)
                    {
                        sum += source[(sourceY * sourceDimensions.Width) + sourceX];
                        count++;
                    }
                }

                destination[(y * destinationDimensions.Width) + x] = ToByteClamped((sum + (count / 2)) / count);
            }
        }

        return destination;
    }

    public static byte[] GenerateMonochromePixels(
        int width,
        int height,
        byte targetValue,
        byte noise,
        int seed,
        int circleCount,
        NoiseSettings noiseSettings,
        float worldOriginX = 0f,
        float worldOriginY = 0f)
    {
        // Legacy full-resolution convenience removed in favor of mip-aware API.
        return GenerateMonochromeMipPixels(
            width,
            height,
            targetValue,
            noise,
            0,
            seed,
            circleCount,
            noiseSettings,
            worldOriginX,
            worldOriginY);
    }

    // Overload that defaults to mip level 0 for callers that omit the mip.
    public static byte[] GenerateMonochromeMipPixels(
        int nativeWidth,
        int nativeHeight,
        byte targetValue,
        byte noise,
        int seed,
        int circleCount,
        NoiseSettings noiseSettings,
        float worldOriginX = 0f,
        float worldOriginY = 0f)
    {
        return GenerateMonochromeMipPixels(nativeWidth, nativeHeight, targetValue, noise, 0, seed, circleCount, noiseSettings, worldOriginX, worldOriginY);
    }

    private static void GenerateNoisePixelsCore(
        byte[] pixels,
        int width,
        int height,
        byte targetValue,
        byte noise,
        int seed,
        NoiseSettings noiseSettings,
        float worldOriginX,
        float worldOriginY,
        float stepSize,
        CancellationToken cancellationToken,
        int mipLevel)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (noise == 0)
        {
            Array.Fill(pixels, targetValue);
            return;
        }

        var noiseSpread = Math.Clamp(noise + 8, 8, CanvasUserSettings.MaxBackgroundNoise);
        const float noiseMin = -1.0f;
        const float noiseMax = 1.0f;
        var pixelCount = checked(width * height);
        var noiseBuffer = ArrayPool<float>.Shared.Rent(pixelCount);
        var positionBatchHeight = Math.Min(height, NoiseBlockSize);
        var positionBatchCount = checked(width * positionBatchHeight);
        var xPositions = ArrayPool<float>.Shared.Rent(positionBatchCount);
        var yPositions = ArrayPool<float>.Shared.Rent(positionBatchCount);
        try
        {
            using var fastNoise = CreateFastNoise(noiseSettings);
            cancellationToken.ThrowIfCancellationRequested();
            using (RenderingDiagnostics.MeasureCurrent(RenderingStage.NativeNoiseGeneration, mipLevel))
            {
                for (var batchStartRow = 0; batchStartRow < height; batchStartRow += positionBatchHeight)
                {
                    var batchHeight = Math.Min(positionBatchHeight, height - batchStartRow);
                    var batchCount = checked(width * batchHeight);
                    for (var row = 0; row < batchHeight; row++)
                    {
                        var rowOffset = row * width;
                        var localWorldY = row * stepSize;
                        for (var column = 0; column < width; column++)
                        {
                            var index = rowOffset + column;
                            xPositions[index] = column * stepSize;
                            yPositions[index] = localWorldY;
                        }
                    }

                    fastNoise.GenPositionArray2D(
                        noiseBuffer.AsSpan(batchStartRow * width, batchCount),
                        xPositions.AsSpan(0, batchCount),
                        yPositions.AsSpan(0, batchCount),
                        worldOriginX,
                        worldOriginY + (batchStartRow * stepSize),
                        seed);
                }
            }

            var range = noiseMax - noiseMin;
            if (range <= 0.0f)
            {
                Array.Fill(pixels, targetValue);
                return;
            }

            var jitterScale = noiseSpread * (float)Math.Max(0.0, noiseSettings.Amplitude);
            var noiseToJitterScale = (2.0f * jitterScale) / range;
            var noiseToJitterOffset = (-noiseMin * noiseToJitterScale) - jitterScale;
            using (RenderingDiagnostics.MeasureCurrent(RenderingStage.Gray8Normalization, mipLevel))
            {
                for (var index = 0; index < pixelCount; index++)
                {
                    if ((index & 0x3FFF) == 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                    }
                    var scaledJitter = (noiseBuffer[index] * noiseToJitterScale) + noiseToJitterOffset;
                    var jitter = scaledJitter >= 0.0f
                        ? (int)(scaledJitter + 0.5f)
                        : (int)(scaledJitter - 0.5f);
                    pixels[index] = ToByteClamped(targetValue + jitter);
                }
            }
        }
        finally
        {
            ArrayPool<float>.Shared.Return(noiseBuffer);
            ArrayPool<float>.Shared.Return(xPositions);
            ArrayPool<float>.Shared.Return(yPositions);
        }
    }

    private static FastNoise CreateFastNoise(NoiseSettings noiseSettings)
    {
        var fastNoise = new FastNoise("FractalFBm");
        fastNoise.Set("Source", new FastNoise("Simplex"));
        fastNoise.Set("Octaves", Math.Max(1, noiseSettings.Octaves));
        fastNoise.Set("Gain", (float)Math.Clamp(noiseSettings.Gain, 0.0, 1.0));
        fastNoise.Set("Lacunarity", (float)Math.Clamp(noiseSettings.Lacunarity, 0.0, 16.0));
        return fastNoise;
    }

    public static (double Min, double Max) GetClassAspectRange(string classification)
    {
        return classification switch
        {
            "Scratches" => (2.0, 4.4),
            "Inclusions" => (0.7, 1.6),
            "Stains / Patches" => (0.6, 1.8),
            "Cracks" => (1.6, 3.2),
            _ => (0.8, 2.0)
        };
    }

    // Defect template pool creation moved to DefectTemplateFactory.

    public static byte[] GenerateCenteredDefectPixels(int width, int height, DeterministicRandom random)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var pixels = new byte[checked(width * height)];
        Array.Fill(pixels, DefectBaseValue);
        var circleCount = random.Next(2, 6);
        var baseCenterX = (width - 1) / 2.0;
        var baseCenterY = (height - 1) / 2.0;
        var maxJitterX = width * 0.24;
        var maxJitterY = height * 0.24;
        var minimumRadius = Math.Max(4.0, Math.Min(width, height) * 0.07);
        var maximumRadius = Math.Max(minimumRadius, Math.Min(width, height) * 0.16);

        for (var circleIndex = 0; circleIndex < circleCount; circleIndex++)
        {
            var centerX = baseCenterX + ((random.NextDouble() * 2 - 1) * maxJitterX);
            var centerY = baseCenterY + ((random.NextDouble() * 2 - 1) * maxJitterY);
            var radius = minimumRadius + (random.NextDouble() * (maximumRadius - minimumRadius));
            var value = ToByteClamped(random.Next(24, 236));

            var left = Math.Max(0, (int)Math.Floor(centerX - radius));
            var right = Math.Min(width - 1, (int)Math.Ceiling(centerX + radius));
            var top = Math.Max(0, (int)Math.Floor(centerY - radius));
            var bottom = Math.Min(height - 1, (int)Math.Ceiling(centerY + radius));

            for (var y = top; y <= bottom; y++)
            {
                var dy = y - centerY;

                for (var x = left; x <= right; x++)
                {
                    var dx = x - centerX;
                    if ((dx * dx) + (dy * dy) > radius * radius)
                    {
                        continue;
                    }

                    var offset = (y * width) + x;
                    pixels[offset] = value;
                }
            }
        }

        return pixels;
    }

    // Bitmap creation helper moved to DefectTemplateFactory for platform isolation.

    private static double Lerp(double a, double b, double t) => a + ((b - a) * t);

    public struct DeterministicRandom(int seed)
    {
        private ulong _state = unchecked((uint)seed) + 0x9E3779B97F4A7C15UL;

        public int Next(int maxValue) => Next(0, maxValue);

        public int Next(int minValue, int maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minValue, maxValue);

            return minValue + (int)(NextUInt64() % (uint)(maxValue - minValue));
        }

        public long NextInt64(long minValue, long maxValue)
        {
            ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(minValue, maxValue);

            return minValue + (long)(NextUInt64() % (ulong)(maxValue - minValue));
        }

        public double NextDouble() => (NextUInt64() >> 11) * (1.0 / (1UL << 53));

        private ulong NextUInt64()
        {
            _state += 0x9E3779B97F4A7C15UL;
            var value = _state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }
}
