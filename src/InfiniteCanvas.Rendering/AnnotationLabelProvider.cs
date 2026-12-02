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

    public SampleAnnotationLabelProviderSet()
    {
        VisualProvider = new SampleAnnotationVisualProvider(AnnotationLabelProviders);
    }

    public IReadOnlyList<ICanvasLabelProvider> AnnotationLabelProviders { get; } =
    [
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Class),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Symbol),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.TileId),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Left),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Top),
        new SampleAnnotationLabelProvider(AnnotationLabelDisplay.LeftTop)
    ];

    public ICanvasItemVisualProvider AnnotationVisualProvider => VisualProvider;

    public SampleAnnotationVisualProvider VisualProvider { get; }
}

public sealed class SampleAnnotationVisualProvider : ICanvasItemVisualProvider
{
    private readonly IReadOnlyList<ICanvasLabelProvider> _labelProviders;
    private readonly ICanvasLabelProvider _priorityProvider;
    private int _labelProviderIndex;

    public SampleAnnotationVisualProvider(IReadOnlyList<ICanvasLabelProvider> labelProviders)
    {
        _labelProviders = labelProviders;
        _priorityProvider = new SampleAnnotationLabelProvider(AnnotationLabelDisplay.Class);
    }

    public int MaxItems { get; private set; } = 512;

    public int MaximumSeverity { get; private set; } = 3;

    public bool IsEnabled => ShowLabels || ShowBoxes;

    public long Revision { get; private set; }

    public AnnotationBoxRenderMode FillMode { get; private set; } = AnnotationBoxRenderMode.Outline;

    public double OutlineThickness { get; private set; } = 2;

    public double LabelSize { get; private set; } = 8.5;

    public bool ShowLabels { get; private set; } = true;

    public bool ShowBoxes { get; private set; } = true;

    public bool CanProvide(ICanvasItem item) => item is SampleAnnotation;

    public double GetPriority(ICanvasItem item) => item is SampleAnnotation annotation
        ? _priorityProvider.GetPriority(annotation)
        : 0;

    public int GetSeverity(ICanvasItem item) => item is SampleAnnotation annotation
        ? annotation.SeverityLevel
        : 0;

    public CanvasItemVisual GetVisual(ICanvasItem item)
    {
        if (item is not SampleAnnotation annotation)
        {
            throw new ArgumentException("The provider only accepts sample annotations.", nameof(item));
        }

        var labelProvider = _labelProviders[Math.Clamp(_labelProviderIndex, 0, _labelProviders.Count - 1)];
        var color = annotation.Color;
        return new CanvasItemVisual(
            color.Blue,
            color.Green,
            color.Red,
            color.Alpha,
            ShowLabels ? labelProvider.GetLabelText(annotation) : string.Empty,
            AnnotationFeaturePresenter.BuildTooltipContent(annotation),
            ShowBoxes ? FillMode switch
            {
                AnnotationBoxRenderMode.Fill => CanvasItemFillMode.Fill,
                AnnotationBoxRenderMode.OutlineAndFill => CanvasItemFillMode.OutlineAndFill,
                _ => CanvasItemFillMode.Outline
            } : CanvasItemFillMode.Outline,
            OutlineThickness,
            LabelSize);
    }

    public void ApplyOptions(
        int labelProviderIndex,
        int maxItems,
        int maximumSeverity,
        AnnotationBoxRenderMode fillMode,
        double outlineThickness,
        double labelSize,
        bool showLabels,
        bool showBoxes)
    {
        _labelProviderIndex = labelProviderIndex;
        MaxItems = maxItems;
        MaximumSeverity = maximumSeverity;
        FillMode = fillMode;
        OutlineThickness = outlineThickness;
        LabelSize = labelSize;
        ShowLabels = showLabels;
        ShowBoxes = showBoxes;
        Revision++;
    }
}