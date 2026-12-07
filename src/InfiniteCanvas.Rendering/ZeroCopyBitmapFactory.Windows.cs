#if WINDOWS
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Runtime.Intrinsics;
using System.Runtime.Intrinsics.X86;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InfiniteCanvas.Core;
using Microsoft.Win32.SafeHandles;
using Gdi = System.Drawing;
using GdiImaging = System.Drawing.Imaging;

namespace InfiniteCanvas.Rendering;

/// <summary>
/// Creates <see cref="InteropBitmap"/> instances that map a native memory section
/// directly into WPF bitmaps. The returned <see cref="InteropBitmap"/> values are
/// backed by the factory's file-mapping section and therefore are only valid while
/// the factory (and its underlying file mapping) remains alive.
/// </summary>
/// <remarks>
/// - Callers should keep the <see cref="ZeroCopyBitmapFactory"/> instance alive
///   for the duration of any <see cref="InteropBitmap"/> usage. Disposing the
///   factory invalidates previously returned bitmaps.
/// - The implementation uses <c>PixelFormats.Bgra32</c> and a tightly-packed
///   stride of <c>width * 4</c> bytes; callers should not assume other formats.
/// </remarks>
public sealed class ZeroCopyBitmapFactory : IDisposable
{
    private const uint PageReadWrite = 0x04;
    private const uint FileMapWrite = 0x0002;
    private static readonly IntPtr InvalidHandleValue = new(-1);

    private readonly object _lifetimeGate = new();
    private readonly Bgra32BufferLayout _layout;
    private SafeFileMappingHandle? _section;
    private IntPtr _view;

    public ZeroCopyBitmapFactory(int width, int height)
    {
        _layout = new Bgra32BufferLayout(width, height);
        var byteCount = (ulong)_layout.ByteCount;

        _section = CreateFileMapping(
            InvalidHandleValue,
            IntPtr.Zero,
            PageReadWrite,
            (uint)(byteCount >> 32),
            (uint)byteCount,
            null);

        if (_section.IsInvalid)
        {
            throw new Win32Exception(Marshal.GetLastWin32Error());
        }

        _view = MapViewOfFile(_section, FileMapWrite, 0, 0, (nuint)_layout.ByteCount);
        if (_view == IntPtr.Zero)
        {
            var error = Marshal.GetLastWin32Error();
            _section.Dispose();
            _section = null;
            throw new Win32Exception(error);
        }
    }

    public int Width => _layout.Width;

    public int Height => _layout.Height;

    /// <summary>The selected instruction set for aligned grayscale row expansion.</summary>
    public static string AlignedRasterMode => Avx2.IsSupported ? "AVX2" : Sse2.IsSupported ? "SSE2" : "Scalar";

    ~ZeroCopyBitmapFactory()
    {
        Dispose(false);
    }

    public unsafe InteropBitmap GenerateFrozenBitmap(
        IEnumerable<ScreenPoint> screenPoints,
        Bgra32Color? color = null)
    {
        ArgumentNullException.ThrowIfNull(screenPoints);

        lock (_lifetimeGate)
        {
            ObjectDisposedException.ThrowIf(_section is null, this);

            NativeMemory.Clear((void*)_view, (nuint)_layout.ByteCount);

            var pixels = (byte*)_view;
            var pixelColor = color ?? Bgra32Color.OpaqueBlue;

            foreach (var point in screenPoints)
            {
                if (!double.IsFinite(point.X) || !double.IsFinite(point.Y))
                {
                    continue;
                }

                var x = (int)point.X;
                var y = (int)point.Y;
                if (!_layout.Contains(x, y))
                {
                    continue;
                }

                var offset = _layout.GetPixelOffset(x, y);
                pixels[offset] = pixelColor.Blue;
                pixels[offset + 1] = pixelColor.Green;
                pixels[offset + 2] = pixelColor.Red;
                pixels[offset + 3] = pixelColor.Alpha;
            }

            // The returned InteropBitmap references the factory's memory section.
            // Keep the factory instance alive while consumers hold references to the bitmap.
            var bitmap = (InteropBitmap)Imaging.CreateBitmapSourceFromMemorySection(
                _section.DangerousGetHandle(),
                _layout.Width,
                _layout.Height,
                PixelFormats.Bgra32,
                _layout.Stride,
                0);

            bitmap.Freeze();
            return bitmap;
        }
    }

    public unsafe InteropBitmap GenerateFrozenBitmap(
        IReadOnlyList<SampleImageTile> tiles,
        IReadOnlyList<SampleAnnotation> annotations,
        CameraSnapshot camera,
        Func<SampleImageTile, BackgroundTileCacheKey, long, ICacheReservation?>? tryReserveCacheEntry = null,
        double minimumSparseTilePixelSize = 0,
        bool showImageTiles = true,
        bool showBackgroundImages = true,
        bool showSparseImageTiles = true,
        bool showAnnotationBoxes = false,
        AnnotationBoxRenderMode annotationBoxRenderMode = AnnotationBoxRenderMode.Outline,
        double annotationOutlineThickness = 1)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(annotations);

        lock (_lifetimeGate)
        {
            ObjectDisposedException.ThrowIf(_section is null, this);
            NativeMemory.Clear((void*)_view, (nuint)_layout.ByteCount);

            var pixels = (byte*)_view;
            if (showImageTiles || showBackgroundImages)
            {
                foreach (var tile in tiles.OrderBy(tile => tile.Priority).ThenBy(tile => tile.Id, StringComparer.Ordinal))
                {
                    DrawTile(pixels, tile, camera, tryReserveCacheEntry, minimumSparseTilePixelSize);
                }
            }

            if (showSparseImageTiles)
            {
                foreach (var annotation in annotations)
                {
                    DrawDefectPatch(pixels, annotation, camera);
                }
            }

            if (showAnnotationBoxes)
            {
                DrawAnnotationBoxes(pixels, annotations, camera, annotationBoxRenderMode, annotationOutlineThickness);
            }

            // The returned InteropBitmap references the factory's memory section.
            // Keep the factory instance alive while consumers hold references to the bitmap.
            var bitmap = (InteropBitmap)Imaging.CreateBitmapSourceFromMemorySection(
                _section.DangerousGetHandle(),
                _layout.Width,
                _layout.Height,
                PixelFormats.Bgra32,
                _layout.Stride,
                0);

            bitmap.Freeze();
            return bitmap;
        }
    }

    public unsafe InteropBitmap GenerateFrozenBitmap(
        IReadOnlyList<SampleImageTile> tiles,
        IReadOnlyList<SampleAnnotation> annotations,
        CameraSnapshot camera,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        double minimumSparseTilePixelSize = 0,
        bool showImageTiles = true,
        bool showBackgroundImages = true,
        bool showSparseImageTiles = true,
        bool showAnnotationBoxes = false,
        AnnotationBoxRenderMode annotationBoxRenderMode = AnnotationBoxRenderMode.Outline,
        double annotationOutlineThickness = 1,
        bool interpolateMinifiedNativePixels = true)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(annotations);
        var descriptors = tiles.Select(tile => tile.CreateBackgroundTileRequest(0).Descriptor);
        return ComposeResidentTiles(descriptors, camera, residentPayloads, annotations,
            showImageTiles || showBackgroundImages, showSparseImageTiles, showAnnotationBoxes,
            annotationBoxRenderMode, annotationOutlineThickness, interpolateMinifiedNativePixels);
    }

    /// <summary>Compose visible Gray8 material descriptors into a frozen BGRA frame.
    /// Missing tiles use their placeholder value. The returned snapshot owns its pixels and
    /// may be published across threads after the factory is reused or disposed.</summary>
    public unsafe BitmapSource RenderMaterialSnapshot(
        IReadOnlyList<BackgroundTileDescriptor> tiles, CameraSnapshot camera,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        lock (_lifetimeGate)
        {
            ObjectDisposedException.ThrowIf(_section is null, this);
            ArgumentNullException.ThrowIfNull(residentPayloads);
            var snapshot = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Bgra32, null);
            snapshot.Lock();
            try
            {
                DrawMaterial((byte*)snapshot.BackBuffer, tiles, camera, residentPayloads, true);
                snapshot.AddDirtyRect(new System.Windows.Int32Rect(0, 0, Width, Height));
            }
            finally
            {
                snapshot.Unlock();
            }
            snapshot.Freeze();
            return snapshot;
        }
    }

    /// <summary>Draws inspection material and defects into an owned frozen frame.</summary>
    public unsafe BitmapSource RenderInspectionSnapshot(
        IReadOnlyList<SampleImageTile> tiles, IReadOnlyList<SampleAnnotation> annotations,
        CameraSnapshot camera, IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        bool drawMaterial, bool showSparseImageTiles, bool showAnnotationBoxes,
        AnnotationBoxRenderMode annotationBoxRenderMode, double annotationOutlineThickness,
        bool interpolateMinifiedNativePixels)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(annotations);
        ArgumentNullException.ThrowIfNull(residentPayloads);
        lock (_lifetimeGate)
        {
            ObjectDisposedException.ThrowIf(_section is null, this);
            var snapshot = new WriteableBitmap(Width, Height, 96, 96, PixelFormats.Bgra32, null);
            snapshot.Lock();
            try
            {
                DrawResidentFrame((byte*)snapshot.BackBuffer, tiles.Select(tile => tile.CreateBackgroundTileRequest(0).Descriptor),
                    camera, residentPayloads, annotations, drawMaterial, showSparseImageTiles, showAnnotationBoxes,
                    annotationBoxRenderMode, annotationOutlineThickness, interpolateMinifiedNativePixels);
                snapshot.AddDirtyRect(new System.Windows.Int32Rect(0, 0, Width, Height));
            }
            finally
            {
                snapshot.Unlock();
            }
            snapshot.Freeze();
            return snapshot;
        }
    }

    private unsafe InteropBitmap ComposeResidentTiles(IEnumerable<BackgroundTileDescriptor> descriptors,
        CameraSnapshot camera, IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        IReadOnlyList<SampleAnnotation> annotations, bool drawMaterial, bool showSparseImageTiles,
        bool showAnnotationBoxes, AnnotationBoxRenderMode annotationBoxRenderMode, double annotationOutlineThickness,
        bool interpolateMinifiedNativePixels)
    {
        ArgumentNullException.ThrowIfNull(residentPayloads);

        lock (_lifetimeGate)
        {
            ObjectDisposedException.ThrowIf(_section is null, this);
            DrawResidentFrame((byte*)_view, descriptors, camera, residentPayloads, annotations, drawMaterial,
                showSparseImageTiles, showAnnotationBoxes, annotationBoxRenderMode, annotationOutlineThickness,
                interpolateMinifiedNativePixels);

            var bitmap = (InteropBitmap)Imaging.CreateBitmapSourceFromMemorySection(
                _section.DangerousGetHandle(),
                _layout.Width,
                _layout.Height,
                PixelFormats.Bgra32,
                _layout.Stride,
                0);

            bitmap.Freeze();
            return bitmap;
        }
    }

    private unsafe void DrawResidentFrame(byte* pixels, IEnumerable<BackgroundTileDescriptor> descriptors,
        CameraSnapshot camera, IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        IReadOnlyList<SampleAnnotation> annotations, bool drawMaterial, bool showSparseImageTiles,
        bool showAnnotationBoxes, AnnotationBoxRenderMode annotationBoxRenderMode, double annotationOutlineThickness,
        bool interpolateMinifiedNativePixels)
    {
        NativeMemory.Clear(pixels, (nuint)_layout.ByteCount);
        if (drawMaterial)
            DrawMaterial(pixels, descriptors, camera, residentPayloads, interpolateMinifiedNativePixels);
        if (showSparseImageTiles)
            foreach (var annotation in annotations) DrawDefectPatch(pixels, annotation, camera);
        if (showAnnotationBoxes)
            DrawAnnotationBoxes(pixels, annotations, camera, annotationBoxRenderMode, annotationOutlineThickness);
    }

    private unsafe void DrawMaterial(byte* pixels, IEnumerable<BackgroundTileDescriptor> descriptors,
        CameraSnapshot camera, IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        bool interpolateMinifiedNativePixels)
    {
        var tiles = BackgroundTileCompositionOrder.Order(descriptors);
        foreach (var tile in tiles)
        {
            if (tile.PixelFormat != BackgroundTilePixelFormat.Gray8)
                throw new NotSupportedException("The material compositor supports Gray8 tiles.");
        }
        var grid = ResidentGrid.TryCreate(tiles, residentPayloads, camera);
        foreach (var tile in tiles)
            DrawResidentTile(pixels, tile, tiles, camera, residentPayloads, grid, interpolateMinifiedNativePixels);
    }

    private unsafe void DrawResidentTile(
        byte* destination,
        BackgroundTileDescriptor tile,
        IReadOnlyList<BackgroundTileDescriptor> tiles,
        CameraSnapshot camera,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        ResidentGrid? grid,
        bool interpolateMinifiedNativePixels)
    {
        using var measurement = RenderingDiagnostics.MeasureCurrent(
            RenderingStage.TileComposition,
            BackgroundTileMipPolicy.SelectMipLevel(camera, tile));
        var topLeft = camera.WorldToScreen(tile.Bounds.X, tile.Bounds.Y);
        var bottomRight = camera.WorldToScreen(tile.Bounds.Right, tile.Bounds.Bottom);
        // A screen pixel belongs to the tile containing its center. At strip
        // overview scales several tile rows can project into a single pixel.
        var left = (int)Math.Clamp(Math.Ceiling(topLeft.X - 0.5), 0, _layout.Width);
        var top = (int)Math.Clamp(Math.Ceiling(topLeft.Y - 0.5), 0, _layout.Height);
        var right = (int)Math.Clamp(Math.Ceiling(bottomRight.X - 0.5), 0, _layout.Width);
        var bottom = (int)Math.Clamp(Math.Ceiling(bottomRight.Y - 0.5), 0, _layout.Height);
        if (left >= right || top >= bottom)
        {
            return;
        }

        var request = new BackgroundTileRequest(tile, BackgroundTileMipPolicy.SelectMipLevel(camera, tile));
        TryGetBestResidentPayload(request, residentPayloads, out var payload);
        if (payload is null)
        {
            FillGrayRectangle(destination, left, top, right, bottom, tile.PlaceholderValue);
            return;
        }

        var sourcePixels = payload.OwnedPixels;
        var sourceWidth = payload.Width;
        var sourceHeight = payload.Height;
        var residentMipLevel = payload.Request.MipLevel;
        // Native payloads can also be minified before the next mip is selected or resident.
        var useMipInterpolation = residentMipLevel > 0
            || (interpolateMinifiedNativePixels && (camera.ScaleX * tile.Bounds.Width < tile.NativePixelWidth
                || camera.ScaleY * tile.Bounds.Height < tile.NativePixelHeight));
        var maxSourceX = sourceWidth - 1;
        var maxSourceY = sourceHeight - 1;
        var cameraOffsetX = camera.OffsetX;
        var cameraOffsetY = camera.OffsetY;
        var cameraScaleX = camera.ScaleX;
        var cameraScaleY = camera.ScaleY;
        var tileX = tile.Bounds.X;
        var tileY = tile.Bounds.Y;
        var tileWidth = tile.Bounds.Width;
        var tileHeight = tile.Bounds.Height;

        var sourceStepX = sourceWidth / (tileWidth * cameraScaleX);
        var firstSourceX = (((left + 0.5 - cameraOffsetX) / cameraScaleX - tileX) * sourceWidth / tileWidth) - 0.5;
        for (var y = top; y < bottom; y++)
        {
            var rowOffset = y * _layout.Stride;
            var destinationOffset = rowOffset + (left * 4);
            if (useMipInterpolation)
            {
                var sampleY = (((y + 0.5 - cameraOffsetY) / cameraScaleY - tileY) * sourceHeight / tileHeight) - 0.5;
                var y0 = (int)Math.Floor(sampleY);
                var fy = sampleY - y0;
                var pixels = sourcePixels.Span;
                // When the selected mip already matches the display grid,
                // expanding Gray8 is sufficient. No interpolation or edge taps.
                if (sourceStepX == 1 && firstSourceX == Math.Floor(firstSourceX) && fy == 0
                    && firstSourceX >= 0 && firstSourceX + (right - left) <= sourceWidth
                    && (uint)y0 < (uint)sourceHeight)
                {
                    var row = pixels.Slice(y0 * sourceWidth + (int)firstSourceX, right - left);
                    ExpandGrayRow(row, destination + destinationOffset);
                    continue;
                }

                // Vertical scrolling often aligns columns exactly, even between mip rows.
                if (sourceStepX == 1 && firstSourceX == Math.Floor(firstSourceX)
                    && firstSourceX >= 0 && firstSourceX + right - left <= sourceWidth
                    && (uint)y0 < (uint)maxSourceY)
                {
                    var start = y0 * sourceWidth + (int)firstSourceX;
                    var upper = pixels.Slice(start, right - left);
                    var lower = pixels.Slice(start + sourceWidth, right - left);
                    BlendGrayRows(upper, lower, fy, destination + destinationOffset);
                    continue;
                }

                for (var screenX = left; screenX < right; screenX++)
                {
                    var sampleX = firstSourceX + (screenX - left) * sourceStepX;
                    var x0 = (int)Math.Floor(sampleX);
                    var fx = sampleX - x0;
                    byte value;
                    if ((uint)x0 < (uint)maxSourceX && (uint)y0 < (uint)maxSourceY)
                    {
                        var i = y0 * sourceWidth + x0;
                        value = Bilinear(pixels[i], pixels[i + 1],
                            pixels[i + sourceWidth], pixels[i + sourceWidth + 1], fx, fy);
                    }
                    else
                    {
                        value = SampleTileEdge(x0, y0, fx, fy, tile, sourceWidth, sourceHeight,
                            sourcePixels, tiles, residentPayloads, residentMipLevel, grid);
                    }
                    WritePackedGrayPixel(destination, destinationOffset, value);
                    destinationOffset += 4;
                }

                continue;
            }

            var worldY = (y - cameraOffsetY) / cameraScaleY;
            var sourceY = Math.Clamp(
                (int)((worldY - tileY) * sourceHeight / tileHeight),
                0,
                maxSourceY);
            var sourceRowOffset = sourceY * sourceWidth;

            for (var x = left; x < right; x++)
            {
                var value = GetResidentTilePixelValue(
                    x,
                    cameraOffsetX,
                    cameraScaleX,
                    tileX,
                    tileWidth,
                    sourceWidth,
                    maxSourceX,
                    sourcePixels,
                    sourceRowOffset);
                WritePackedGrayPixel(destination, destinationOffset, value);
                destinationOffset += 4;
            }
        }
    }

    private static bool TryGetBestResidentPayload(
        BackgroundTileRequest request,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        out BackgroundTilePayload? payload)
    {
        if (residentPayloads.TryGetValue(request.CacheKey, out var exactPayload))
        {
            payload = exactPayload;
            return true;
        }

        var key = request.CacheKey;
        for (var distance = 1; distance <= BackgroundTileMipPolicy.MaxMipLevel; distance++)
        {
            var finer = key.MipLevel - distance;
            var coarser = key.MipLevel + distance;
            if ((finer >= 0 && residentPayloads.TryGetValue(key with { MipLevel = finer }, out payload))
                || (coarser <= BackgroundTileMipPolicy.MaxMipLevel
                    && residentPayloads.TryGetValue(key with { MipLevel = coarser }, out payload)))
                return true;
        }

        payload = null;
        return false;
    }

    private unsafe void DrawTile(
        byte* destination,
        SampleImageTile tile,
        CameraSnapshot camera,
        Func<SampleImageTile, BackgroundTileCacheKey, long, ICacheReservation?>? tryReserveCacheEntry,
        double minimumSparseTilePixelSize)
    {
        using var measurement = RenderingDiagnostics.MeasureCurrent(
            RenderingStage.TileComposition,
            BackgroundTileMipPolicy.SelectMipLevel(camera));
        var topLeft = camera.WorldToScreen(tile.Bounds.X, tile.Bounds.Y);
        var bottomRight = camera.WorldToScreen(tile.Bounds.Right, tile.Bounds.Bottom);
        var left = Math.Clamp((int)Math.Floor(topLeft.X), 0, _layout.Width);
        var top = Math.Clamp((int)Math.Floor(topLeft.Y), 0, _layout.Height);
        var right = Math.Clamp((int)Math.Ceiling(bottomRight.X), 0, _layout.Width);
        var bottom = Math.Clamp((int)Math.Ceiling(bottomRight.Y), 0, _layout.Height);
        if (left >= right || top >= bottom)
        {
            return;
        }

        var mipLevel = BackgroundTileMipPolicy.SelectMipLevel(camera);
        byte[]? sourcePixels = null;
        var residentMipLevel = mipLevel;
        // Skip generation requests for tiles below the sparse threshold
        // (ICW-P1-SETTINGS-VALIDATION). Resident pixels stay visible; only
        // new generation work is skipped for tiles that are too small on
        // screen to justify materialization.
        var hasSourcePixels = tile.ShouldGenerateForPixelSize(camera, minimumSparseTilePixelSize)
            && tile.TryGetPixelsNonBlocking(
                mipLevel,
                out sourcePixels,
                out residentMipLevel,
                tryReserveCacheEntry is null ? null : (key, byteCost) => tryReserveCacheEntry(tile, key, byteCost));
        if (!hasSourcePixels)
        {
            FillGrayRectangle(destination, left, top, right, bottom, tile.PlaceholderValue);
            return;
        }
        var sourceDimensions = BackgroundTileMipPolicy.GetDimensions(tile.PixelWidth, tile.PixelHeight, residentMipLevel);
        var cameraOffsetX = camera.OffsetX;
        var cameraOffsetY = camera.OffsetY;
        var cameraScaleX = camera.ScaleX;
        var cameraScaleY = camera.ScaleY;
        var tileX = tile.Bounds.X;
        var tileY = tile.Bounds.Y;
        var tileWidth = tile.Bounds.Width;
        var tileHeight = tile.Bounds.Height;
        var sourceWidth = sourceDimensions.Width;
        var sourceHeight = sourceDimensions.Height;
        var useMipInterpolation = residentMipLevel > 0;
        var maxSourceX = sourceWidth - 1;
        var maxSourceY = sourceHeight - 1;

        for (var y = top; y < bottom; y++)
        {
            var rowOffset = y * _layout.Stride;
            var destinationOffset = rowOffset + (left * 4);
            if (useMipInterpolation)
            {
                for (var screenX = left; screenX < right; screenX++)
                {
                    var value = GetInterpolatedResidentTilePixelValue(
                        screenX,
                        y,
                        cameraOffsetX,
                        cameraOffsetY,
                        cameraScaleX,
                        cameraScaleY,
                        tileX,
                        tileY,
                        tileWidth,
                        tileHeight,
                        sourceWidth,
                        sourceHeight,
                        sourcePixels);
                    WritePackedGrayPixel(destination, destinationOffset, value);
                    destinationOffset += 4;
                }

                continue;
            }

            var worldY = (y - cameraOffsetY) / cameraScaleY;
            var sourceY = Math.Clamp(
                (int)((worldY - tileY) * sourceHeight / tileHeight),
                0,
                maxSourceY);
            var sourceRowOffset = sourceY * sourceWidth;

            var x = left;
            if (Sse2.IsSupported)
            {
                for (; x + 3 < right; x += 4)
                {
                    var value0 = GetResidentTilePixelValue(
                        x,
                        cameraOffsetX,
                        cameraScaleX,
                        tileX,
                        tileWidth,
                        sourceWidth,
                        maxSourceX,
                        sourcePixels,
                        sourceRowOffset);
                    var value1 = GetResidentTilePixelValue(
                        x + 1,
                        cameraOffsetX,
                        cameraScaleX,
                        tileX,
                        tileWidth,
                        sourceWidth,
                        maxSourceX,
                        sourcePixels,
                        sourceRowOffset);
                    var value2 = GetResidentTilePixelValue(
                        x + 2,
                        cameraOffsetX,
                        cameraScaleX,
                        tileX,
                        tileWidth,
                        sourceWidth,
                        maxSourceX,
                        sourcePixels,
                        sourceRowOffset);
                    var value3 = GetResidentTilePixelValue(
                        x + 3,
                        cameraOffsetX,
                        cameraScaleX,
                        tileX,
                        tileWidth,
                        sourceWidth,
                        maxSourceX,
                        sourcePixels,
                        sourceRowOffset);
                    WriteGrayPixels4(destination, destinationOffset, value0, value1, value2, value3);
                    destinationOffset += 16;
                }
            }

            for (; x < right; x++)
            {
                var value = GetResidentTilePixelValue(
                    x,
                    cameraOffsetX,
                    cameraScaleX,
                    tileX,
                    tileWidth,
                    sourceWidth,
                    maxSourceX,
                    sourcePixels,
                    sourceRowOffset);
                WritePackedGrayPixel(destination, destinationOffset, value);
                destinationOffset += 4;
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte GetResidentTilePixelValue(
        int screenX,
        double cameraOffsetX,
        double cameraScaleX,
        double tileX,
        double tileWidth,
        int sourceWidth,
        int maxSourceX,
        ReadOnlyMemory<byte> sourcePixels,
        int sourceRowOffset)
    {
        var worldX = (screenX - cameraOffsetX) / cameraScaleX;
        var sourceX = Math.Clamp(
            (int)((worldX - tileX) * sourceWidth / tileWidth),
            0,
            maxSourceX);
        return sourcePixels.Span[sourceRowOffset + sourceX];
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte GetInterpolatedResidentTilePixelValue(
        int screenX,
        int screenY,
        double cameraOffsetX,
        double cameraOffsetY,
        double cameraScaleX,
        double cameraScaleY,
        double tileX,
        double tileY,
        double tileWidth,
        double tileHeight,
        int sourceWidth,
        int sourceHeight,
        ReadOnlyMemory<byte> sourcePixels)
    {
        var sourcePositionX = Math.Clamp(
            ((((screenX + 0.5) - cameraOffsetX) / cameraScaleX - tileX) * sourceWidth / tileWidth) - 0.5,
            0.0,
            sourceWidth - 1.0);
        var sourcePositionY = Math.Clamp(
            ((((screenY + 0.5) - cameraOffsetY) / cameraScaleY - tileY) * sourceHeight / tileHeight) - 0.5,
            0.0,
            sourceHeight - 1.0);
        var leftX = (int)sourcePositionX;
        var topY = (int)sourcePositionY;
        var rightX = Math.Min(leftX + 1, sourceWidth - 1);
        var bottomY = Math.Min(topY + 1, sourceHeight - 1);
        var horizontalFraction = sourcePositionX - leftX;
        var verticalFraction = sourcePositionY - topY;
        var pixels = sourcePixels.Span;
        var topLeft = pixels[(topY * sourceWidth) + leftX];
        var topRight = pixels[(topY * sourceWidth) + rightX];
        var bottomLeft = pixels[(bottomY * sourceWidth) + leftX];
        var bottomRight = pixels[(bottomY * sourceWidth) + rightX];
        var top = topLeft + ((topRight - topLeft) * horizontalFraction);
        var bottom = bottomLeft + ((bottomRight - bottomLeft) * horizontalFraction);
        return (byte)Math.Clamp(
            (int)Math.Round(top + ((bottom - top) * verticalFraction), MidpointRounding.AwayFromZero),
            byte.MinValue,
            byte.MaxValue);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Bilinear(byte tl, byte tr, byte bl, byte br, double fx, double fy)
    {
        var top = tl + (tr - tl) * fx;
        var bottom = bl + (br - bl) * fx;
        return (byte)(top + (bottom - top) * fy + 0.5);
    }

    private static byte SampleTileEdge(int x, int y, double fx, double fy, BackgroundTileDescriptor tile,
        int width, int height, ReadOnlyMemory<byte> pixels, IReadOnlyList<BackgroundTileDescriptor> tiles,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> resident, int mip, ResidentGrid? grid)
    {
        byte Sample(int sx, int sy) => GetMipPixelAcrossTileBoundary(
            tile, width, height, sx, sy,
            pixels, tiles, resident, mip, grid);

        return Bilinear(Sample(x, y), Sample(x + 1, y), Sample(x, y + 1), Sample(x + 1, y + 1), fx, fy);
    }

    private static byte GetMipPixelAcrossTileBoundary(
        BackgroundTileDescriptor tile,
        int sourceWidth,
        int sourceHeight,
        int sourceX,
        int sourceY,
        ReadOnlyMemory<byte> sourcePixels,
        IReadOnlyList<BackgroundTileDescriptor> tiles,
        IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> residentPayloads,
        int residentMipLevel, ResidentGrid? grid)
    {
        if (sourceX >= 0 && sourceX < sourceWidth && sourceY >= 0 && sourceY < sourceHeight)
        {
            return sourcePixels.Span[(sourceY * sourceWidth) + sourceX];
        }

        var clampedX = Math.Clamp(sourceX, 0, sourceWidth - 1);
        var clampedY = Math.Clamp(sourceY, 0, sourceHeight - 1);
        if (TrySampleNeighbor(sourceX, sourceY, out var sample))
        {
            return sample;
        }

        // At an outer corner the diagonal tile may be absent while a side
        // neighbor is present. Extend that row/column across the outer edge.
        if (clampedX != sourceX && clampedY != sourceY
            && (TrySampleNeighbor(sourceX, clampedY, out sample)
                || TrySampleNeighbor(clampedX, sourceY, out sample)))
        {
            return sample;
        }

        return sourcePixels.Span[clampedY * sourceWidth + clampedX];

        bool TrySampleNeighbor(int x, int y, out byte value)
        {
            var wx = tile.Bounds.X + (x + 0.5) * tile.Bounds.Width / sourceWidth;
            var wy = tile.Bounds.Y + (y + 0.5) * tile.Bounds.Height / sourceHeight;
            if (grid is not null)
            {
                if (grid.Find(wx, wy) is { } neighbor && neighbor.Request.MipLevel == residentMipLevel && neighbor.Request.Descriptor.SourceId == tile.SourceId)
                {
                    value = SamplePayload(neighbor, wx, wy);
                    return true;
                }
                value = 0;
                return false;
            }

            for (var i = tiles.Count - 1; i >= 0; i--)
            {
                var adjacent = tiles[i];
                if (adjacent.SourceId != tile.SourceId) continue;
                var bounds = adjacent.Bounds;
                if (wx < bounds.X || wx >= bounds.Right || wy < bounds.Y || wy >= bounds.Bottom)
                    continue;

                if (!residentPayloads.TryGetValue(new BackgroundTileRequest(adjacent, residentMipLevel).CacheKey, out var payload))
                    continue;

                value = SamplePayload(payload, wx, wy);
                return true;
            }

            value = 0;
            return false;
        }
    }

    private static byte SamplePayload(BackgroundTilePayload payload, double x, double y)
    {
        var bounds = payload.Request.Descriptor.Bounds;
        var px = Math.Clamp((int)((x - bounds.X) * payload.Width / bounds.Width), 0, payload.Width - 1);
        var py = Math.Clamp((int)((y - bounds.Y) * payload.Height / bounds.Height), 0, payload.Height - 1);
        return payload.OwnedPixels.Span[py * payload.Width + px];
    }

    // Regular inspection grids can resolve interpolation taps by cell even
    // when thousands of tile rows share a viewport. Irregular layouts keep
    // the ordered bounds search for overlaps and variable tile dimensions.
    private sealed class ResidentGrid(SpatialBounds origin)
    {
        private readonly Dictionary<(double Column, double Row), BackgroundTilePayload> _cells = new();

        public static ResidentGrid? TryCreate(IReadOnlyList<BackgroundTileDescriptor> tiles,
            IReadOnlyDictionary<BackgroundTileCacheKey, BackgroundTilePayload> payloads, CameraSnapshot camera)
        {
            if (tiles.Count < 2 || payloads.Count < 2) return null;
            var origin = tiles[0].Bounds;
            if (origin.Width <= 0 || origin.Height <= 0) return null;
            var grid = new ResidentGrid(origin);
            foreach (var tile in tiles)
            {
                var request = new BackgroundTileRequest(tile, BackgroundTileMipPolicy.SelectMipLevel(camera, tile));
                if (!TryGetBestResidentPayload(request, payloads, out var payload) || payload is null) continue;
                var bounds = tile.Bounds;
                var col = (bounds.X - origin.X) / origin.Width;
                var row = (bounds.Y - origin.Y) / origin.Height;
                if (bounds.Width != origin.Width || bounds.Height != origin.Height
                    || col != Math.Floor(col) || row != Math.Floor(row)
                    || !grid._cells.TryAdd((col, row), payload))
                    return null;
            }
            return grid;
        }

        public BackgroundTilePayload? Find(double x, double y) =>
            _cells.GetValueOrDefault((Math.Floor((x - origin.X) / origin.Width),
                Math.Floor((y - origin.Y) / origin.Height)));
    }

    private unsafe void DrawDefectPatch(byte* destination, SampleAnnotation annotation, CameraSnapshot camera)
    {
        using var measurement = RenderingDiagnostics.MeasureCurrent(RenderingStage.SparseComposition, 0);
        // Patch geometry uses the pixel-payload dimensions. The GDI+ LockBits
        // source read was dead: its value was discarded because the display
        // value comes from DefectPixels via DefectOverlaySampler (ICW-321
        // F-008). Removing it also dissolves the dispose-vs-render race on the
        // pooled DefectBitmap and precedes the ICW-102 rescope.
        var imageWidth = annotation.DefectPixelWidth;
        var imageHeight = annotation.DefectPixelHeight;

        var imageLeftWorld = annotation.Bounds.X + ((annotation.Bounds.Width - imageWidth) / 2.0);
        var imageTopWorld = annotation.Bounds.Y + ((annotation.Bounds.Height - imageHeight) / 2.0);
        var imageRightWorld = imageLeftWorld + imageWidth;
        var imageBottomWorld = imageTopWorld + imageHeight;
        var topLeft = camera.WorldToScreen(imageLeftWorld, imageTopWorld);
        var bottomRight = camera.WorldToScreen(imageRightWorld, imageBottomWorld);
        var left = Math.Clamp((int)Math.Floor(topLeft.X), 0, _layout.Width);
        var top = Math.Clamp((int)Math.Floor(topLeft.Y), 0, _layout.Height);
        var right = Math.Clamp((int)Math.Ceiling(bottomRight.X), 0, _layout.Width);
        var bottom = Math.Clamp((int)Math.Ceiling(bottomRight.Y), 0, _layout.Height);
        if (left >= right || top >= bottom)
        {
            return;
        }

        for (var y = top; y < bottom; y++)
        {
            var rowOffset = y * _layout.Stride;
            var destinationOffset = rowOffset + (left * 4);
            var worldY = (y - camera.OffsetY) / camera.ScaleY;

            for (var x = left; x < right; x++)
            {
                var worldX = (x - camera.OffsetX) / camera.ScaleX;
                var currentValue = destination[destinationOffset];
                var displayValue = DefectOverlaySampler.ResolveDisplayValue(currentValue, annotation, worldX, worldY);
                WritePackedGrayPixel(destination, destinationOffset, displayValue);
                destinationOffset += 4;
            }
        }
    }

    private unsafe void DrawAnnotationBoxes(
        byte* destination,
        IReadOnlyList<SampleAnnotation> annotations,
        CameraSnapshot camera,
        AnnotationBoxRenderMode renderMode,
        double outlineThickness)
    {
        var thickness = Math.Clamp((int)Math.Ceiling(outlineThickness), 1, 8);
        foreach (var annotation in annotations)
        {
            var topLeft = camera.WorldToScreen(annotation.Bounds.X, annotation.Bounds.Y);
            var bottomRight = camera.WorldToScreen(annotation.Bounds.Right, annotation.Bounds.Bottom);
            var left = Math.Clamp((int)Math.Floor(topLeft.X), 0, _layout.Width);
            var top = Math.Clamp((int)Math.Floor(topLeft.Y), 0, _layout.Height);
            var right = Math.Clamp((int)Math.Ceiling(bottomRight.X), 0, _layout.Width);
            var bottom = Math.Clamp((int)Math.Ceiling(bottomRight.Y), 0, _layout.Height);
            if (left >= right || top >= bottom)
            {
                continue;
            }

            var color = annotation.Color;
            if (renderMode is AnnotationBoxRenderMode.Fill or AnnotationBoxRenderMode.OutlineAndFill)
            {
                var fillAlpha = renderMode == AnnotationBoxRenderMode.Fill ? (byte)220 : (byte)64;
                for (var y = top; y < bottom; y++)
                {
                    var rowOffset = y * _layout.Stride;
                    for (var x = left; x < right; x++)
                    {
                        BlendColor(destination, rowOffset + (x * 4), color, fillAlpha);
                    }
                }
            }

            if (renderMode is AnnotationBoxRenderMode.Outline or AnnotationBoxRenderMode.OutlineAndFill)
            {
                var topEdge = Math.Min(bottom, top + thickness);
                var bottomEdge = Math.Max(topEdge, bottom - thickness);
                for (var y = top; y < topEdge; y++)
                {
                    DrawHorizontalEdge(destination, y, left, right, color, _layout.Stride);
                }

                for (var y = bottomEdge; y < bottom; y++)
                {
                    DrawHorizontalEdge(destination, y, left, right, color, _layout.Stride);
                }

                var leftEdge = Math.Min(right, left + thickness);
                var rightEdge = Math.Max(leftEdge, right - thickness);
                for (var y = topEdge; y < bottomEdge; y++)
                {
                    var rowOffset = y * _layout.Stride;
                    for (var x = left; x < leftEdge; x++)
                    {
                        BlendColor(destination, rowOffset + (x * 4), color, color.Alpha);
                    }

                    for (var x = rightEdge; x < right; x++)
                    {
                        BlendColor(destination, rowOffset + (x * 4), color, color.Alpha);
                    }
                }
            }
        }
    }

    private unsafe void DrawHorizontalEdge(
        byte* destination,
        int y,
        int left,
        int right,
        Bgra32Color color,
        int stride)
    {
        var rowOffset = y * stride;
        for (var x = left; x < right; x++)
        {
            BlendColor(destination, rowOffset + (x * 4), color, color.Alpha);
        }
    }

    private static unsafe void BlendColor(byte* destination, int offset, Bgra32Color color, byte opacity)
    {
        var alpha = (color.Alpha * opacity + 127) / 255;
        if (alpha == 0)
        {
            return;
        }

        if (alpha == 255)
        {
            destination[offset] = color.Blue;
            destination[offset + 1] = color.Green;
            destination[offset + 2] = color.Red;
            destination[offset + 3] = byte.MaxValue;
            return;
        }

        var inverseAlpha = 255 - alpha;
        destination[offset] = (byte)((color.Blue * alpha + destination[offset] * inverseAlpha + 127) / 255);
        destination[offset + 1] = (byte)((color.Green * alpha + destination[offset + 1] * inverseAlpha + 127) / 255);
        destination[offset + 2] = (byte)((color.Red * alpha + destination[offset + 2] * inverseAlpha + 127) / 255);
        destination[offset + 3] = byte.MaxValue;
    }

    private static unsafe void WritePackedGrayPixel(byte* destination, int offset, byte value)
    {
        *(uint*)(destination + offset) = 0xFF000000u | ((uint)value * 0x00010101u);
    }

    private unsafe void FillGrayRectangle(byte* destination, int left, int top, int right, int bottom, byte value)
    {
        var gray = 0xFF000000u | ((uint)value * 0x00010101u);
        for (var y = top; y < bottom; y++)
            new Span<uint>(destination + y * _layout.Stride + left * 4, right - left).Fill(gray);
    }

    private static unsafe void ExpandGrayRow(ReadOnlySpan<byte> row, byte* destination)
    {
        var x = 0;
        if (Avx2.IsSupported)
        {
            var shuffle = Vector256.Create(Vector128.Create(
                (byte)0, 0, 0, 0x80, 1, 1, 1, 0x80, 2, 2, 2, 0x80, 3, 3, 3, 0x80));
            var alpha = Vector256.Create(0xFF000000u).AsByte();
            for (; x <= row.Length - 8; x += 8)
            {
                var lower = Vector128.CreateScalar(Unsafe.ReadUnaligned<uint>(ref Unsafe.AsRef(in row[x])));
                var upper = Vector128.CreateScalar(Unsafe.ReadUnaligned<uint>(ref Unsafe.AsRef(in row[x + 4])));
                var expanded = Avx2.Shuffle(Vector256.Create(lower, upper).AsByte(), shuffle);
                Avx.Store(destination + x * 4, Avx2.Or(expanded, alpha));
            }
        }

        if (Sse2.IsSupported)
        {
            for (; x <= row.Length - 4; x += 4)
                WriteGrayPixels4(destination, x * 4, row[x], row[x + 1], row[x + 2], row[x + 3]);
        }

        for (; x < row.Length; x++)
            WritePackedGrayPixel(destination, x * 4, row[x]);
    }

    private static unsafe void BlendGrayRows(ReadOnlySpan<byte> upper, ReadOnlySpan<byte> lower, double fraction, byte* destination)
    {
        var x = 0;
        if (Avx2.IsSupported)
        {
            var blend = Vector256.Create(fraction);
            var rounding = Vector256.Create(0.5);
            fixed (byte* upperPixels = upper, lowerPixels = lower)
            {
                for (; x <= upper.Length - 4; x += 4)
                {
                    var a = Avx.ConvertToVector256Double(Sse41.ConvertToVector128Int32(upperPixels + x));
                    var b = Avx.ConvertToVector256Double(Sse41.ConvertToVector128Int32(lowerPixels + x));
                    var result = Avx.Add(Avx.Add(a, Avx.Multiply(Avx.Subtract(b, a), blend)), rounding);
                    var gray = Avx.ConvertToVector128Int32WithTruncation(result);
                    var packed = Sse2.PackUnsignedSaturate(Sse2.PackSignedSaturate(gray, gray), Vector128<short>.Zero);
                    var channels = Sse2.UnpackLow(packed, packed);
                    var bgra = Sse2.UnpackLow(channels, channels);
                    Sse2.Store(destination + x * 4, Sse2.Or(bgra, Vector128.Create(0xFF000000u).AsByte()));
                }
            }
        }

        for (; x < upper.Length; x++)
            WritePackedGrayPixel(destination, x * 4, (byte)(upper[x] + (lower[x] - upper[x]) * fraction + 0.5));
    }

    private static unsafe void WriteGrayPixels4(
        byte* destination,
        int offset,
        byte value0,
        byte value1,
        byte value2,
        byte value3)
    {
        var packed = (uint)value0
            | ((uint)value1 << 8)
            | ((uint)value2 << 16)
            | ((uint)value3 << 24);
        var grayscale = Vector128.CreateScalar(packed).AsByte();
        var duplicatedChannels = Sse2.UnpackLow(grayscale, grayscale);
        var expanded = Sse2.UnpackLow(duplicatedChannels, duplicatedChannels);
        var alpha = Vector128.Create(0xFF000000u).AsByte();
        Sse2.Store(destination + offset, Sse2.Or(expanded, alpha));
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    private void Dispose(bool disposing)
    {
        lock (_lifetimeGate)
        {
            if (_view != IntPtr.Zero)
            {
                UnmapViewOfFile(_view);
                _view = IntPtr.Zero;
            }

            _section?.Dispose();
            _section = null;
        }
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileMappingW", SetLastError = true)]
    private static extern SafeFileMappingHandle CreateFileMapping(
        IntPtr file,
        IntPtr fileMappingAttributes,
        uint protection,
        uint maximumSizeHigh,
        uint maximumSizeLow,
        string? name);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr MapViewOfFile(
        SafeFileMappingHandle fileMapping,
        uint desiredAccess,
        uint fileOffsetHigh,
        uint fileOffsetLow,
        nuint bytesToMap);

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnmapViewOfFile(IntPtr baseAddress);

    private sealed class SafeFileMappingHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        private SafeFileMappingHandle()
            : base(true)
        {
        }

        protected override bool ReleaseHandle()
        {
            return CloseHandle(handle);
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr handle);
    }
}
#endif
