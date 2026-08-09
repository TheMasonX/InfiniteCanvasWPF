using System.Globalization;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Rendering;

public enum AnnotationLabelDisplay
{
    Class,
    Symbol,
    TileId,
    Left,
    Top,
    LeftTop
}

public interface IAnnotationLabelProvider : ICanvasLabelProvider
{
    AnnotationLabelDisplay Display { get; }

    double GetPriority(SampleAnnotation annotation);

    string GetLabelText(SampleAnnotation annotation, AnnotationLabelDisplay display);
}

public sealed class SampleAnnotationLabelProvider : IAnnotationLabelProvider
{
    public SampleAnnotationLabelProvider(AnnotationLabelDisplay display)
    {
        Display = display;
    }

    public static SampleAnnotationLabelProvider Default { get; } = new(AnnotationLabelDisplay.Class);

    public AnnotationLabelDisplay Display { get; }

    public string Id => Display.ToString();

    public string DisplayName => Display switch
    {
        AnnotationLabelDisplay.TileId => "Tile ID",
        AnnotationLabelDisplay.LeftTop => "Left, Top",
        _ => Display.ToString()
    };

    public bool CanProvide(ICanvasItem item) => item is SampleAnnotation;

    public double GetPriority(ICanvasItem item) => GetPriority((SampleAnnotation)item);

    public string GetLabelText(ICanvasItem item) => GetLabelText((SampleAnnotation)item, Display);

    public double GetPriority(SampleAnnotation annotation)
    {
        ArgumentNullException.ThrowIfNull(annotation);

        var area = annotation.Bounds.Width * annotation.Bounds.Height;
        if (!double.IsFinite(area) || !double.IsFinite(annotation.Metrics.Severity))
        {
            return 0;
        }

        return annotation.Metrics.Severity * area;
    }

    public string GetLabelText(SampleAnnotation annotation, AnnotationLabelDisplay display)
    {
        ArgumentNullException.ThrowIfNull(annotation);

        return display switch
        {
            AnnotationLabelDisplay.Class => annotation.Classification,
            AnnotationLabelDisplay.Symbol => annotation.Classification.Length == 0
                ? string.Empty
                : annotation.Classification[..1],
            AnnotationLabelDisplay.TileId => annotation.TileId,
            AnnotationLabelDisplay.Left => FormatCoordinate(annotation.Bounds.X),
            AnnotationLabelDisplay.Top => FormatCoordinate(annotation.Bounds.Y),
            AnnotationLabelDisplay.LeftTop => $"{FormatCoordinate(annotation.Bounds.X)}, {FormatCoordinate(annotation.Bounds.Y)}",
            _ => annotation.Classification
        };
    }

    private static string FormatCoordinate(double coordinate) =>
        coordinate.ToString("G", CultureInfo.InvariantCulture);
}

public sealed class SampleAnnotationLabelProviderSet : ICanvasProviderSet
{
    public static SampleAnnotationLabelProviderSet Default { get; } = new();

    public IReadOnlyList<ICanvasLabelProvider> AnnotationLabelProviders { get; } =
    [
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Class),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Symbol),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.TileId),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Left),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Top),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.LeftTop)
    ];
}