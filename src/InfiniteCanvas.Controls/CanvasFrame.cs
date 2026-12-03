using System.Windows.Media;
using System.Windows.Media.Imaging;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Controls;

/// <summary>
/// The frame boundary between the host render pipeline and the canvas
/// (ICW-315, ADR-0007). It carries the frozen raster plus the items,
/// viewport, and counts that describe one published frame.
/// The canvas displays the raster and never touches its backing memory
/// section, so the zero-copy buffer handoff stays intact
/// (ICW-P0-BUFFER-REUSE-SYNC, ICW-318).
/// </summary>
public sealed class CanvasFrame
{
    /// <summary>Builds a frame from the raster and visible items captured for one render request.</summary>
    public CanvasFrame(
        BitmapSource raster,
        IReadOnlyList<ICanvasItem> items,
        SpatialBounds viewport,
        int totalItemCount,
        CanvasFrameIdentity identity,
        CanvasLayerPlan? layerPlan = null)
        : this(raster, items, viewport, items?.Count ?? throw new ArgumentNullException(nameof(items)),
            totalItemCount, raster?.PixelWidth ?? throw new ArgumentNullException(nameof(raster)),
            raster.PixelHeight, checked((int)identity.RenderSequence), identity, layerPlan)
    {
    }

    public CanvasFrame(
        BitmapSource raster,
        IReadOnlyList<ICanvasItem> items,
        SpatialBounds viewport,
        int visibleItemCount,
        int totalItemCount,
        int width,
        int height,
        int revision = 0,
        CanvasFrameIdentity? identity = null,
        CanvasLayerPlan? layerPlan = null)
    {
        ArgumentNullException.ThrowIfNull(raster);
        ArgumentNullException.ThrowIfNull(items);
        if (visibleItemCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(visibleItemCount));
        }

        if (totalItemCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(totalItemCount));
        }

        // Count-consistency validation (ICW-316A): the visible count cannot
        // exceed the total, and the items list is exactly the visible set.
        if (visibleItemCount > totalItemCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(visibleItemCount),
                "VisibleItemCount cannot exceed TotalItemCount.");
        }

        if (items.Count != visibleItemCount)
        {
            throw new ArgumentException(
                "The items list count must equal visibleItemCount.",
                nameof(items));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width));
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height));
        }

        // Raster-dimension validation against ImageSource metadata (ICW-316A).
        // The raster must match the frame's declared pixel size so the shell
        // and overlay math stay aligned with the frozen image.
        if (raster.PixelWidth != width || raster.PixelHeight != height)
        {
            throw new ArgumentException(
                $"Raster dimensions {raster.PixelWidth}x{raster.PixelHeight} do not match frame dimensions {width}x{height}.",
                nameof(raster));
        }

        if (!raster.IsFrozen)
        {
            throw new ArgumentException(
                "CanvasFrame requires a frozen raster.",
                nameof(raster));
        }

        Raster = raster;
        Items = Array.AsReadOnly(items.ToArray());
        Viewport = viewport;
        VisibleItemCount = visibleItemCount;
        TotalItemCount = totalItemCount;
        Width = width;
        Height = height;
        Revision = revision;
        var frameIdentity = identity ?? CanvasFrameIdentity.Default(revision);
        if (frameIdentity.RenderSequence != revision)
        {
            throw new ArgumentException(
                "CanvasFrame revision must match CanvasFrameIdentity.RenderSequence.",
                nameof(identity));
        }

        Identity = frameIdentity;
        LayerPlan = layerPlan ?? new CanvasLayerPlan(
        [
            new(CanvasLayerKind.Raster, true, Identity.RenderSequence),
            new(CanvasLayerKind.BackgroundMaterial, true, Identity.LayerRevisions.Background),
            new(CanvasLayerKind.DefectImagery, true, Identity.LayerRevisions.Defect),
            new(CanvasLayerKind.TileGrid, true, Identity.LayerRevisions.TileGrid),
            new(CanvasLayerKind.Annotations, true, Identity.LayerRevisions.Annotations),
            new(CanvasLayerKind.Labels, true, Identity.LayerRevisions.Annotations),
            new(CanvasLayerKind.Selection, true, Identity.SelectionRevision),
            new(CanvasLayerKind.Pixelometer, true, Identity.LayerRevisions.Pixelometer)
        ]);
    }

    /// <summary>Frozen raster image displayed by the canvas.</summary>
    public BitmapSource Raster { get; }

    /// <summary>Items visible in this frame.</summary>
    public IReadOnlyList<ICanvasItem> Items { get; }

    /// <summary>World viewport this frame was rendered for.</summary>
    public SpatialBounds Viewport { get; }

    /// <summary>Project host world coordinates into the pixel-sized overlay space of this frame.</summary>
    public ScreenPoint WorldToRaster(double x, double y)
    {
        if (Viewport.Width == 0 || Viewport.Height == 0)
            throw new InvalidOperationException("An empty viewport has no projection.");
        return new((x - Viewport.X) / Viewport.Width * Width, (y - Viewport.Y) / Viewport.Height * Height);
    }

    /// <summary>Map a raster position into the host's world coordinate system.</summary>
    public (double X, double Y) RasterToWorld(double x, double y) =>
        (Viewport.X + x / Width * Viewport.Width, Viewport.Y + y / Height * Viewport.Height);

    public int VisibleItemCount { get; }

    public int TotalItemCount { get; }

    /// <summary>Raster width in pixels.</summary>
    public int Width { get; }

    /// <summary>Raster height in pixels.</summary>
    public int Height { get; }

    /// <summary>
    /// Stale-frame revision identity (ICW-316A, ICW-328). The host assigns a
    /// monotonic render-request version. The canvas discards any frame whose
    /// revision is not newer than the last one displayed, so an out-of-order
    /// publish can never overwrite newer frame state. Hosts that publish
    /// frames must pass an increasing value; the default of zero is accepted
    /// only as the first frame.
    /// </summary>
    public int Revision { get; }

    public CanvasFrameIdentity Identity { get; }

    public CanvasLayerPlan LayerPlan { get; }
}
