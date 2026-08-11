namespace InfiniteCanvas.Core;

public enum CanvasItemFillMode
{
    Outline,
    Fill,
    OutlineAndFill
}

/// <summary>
/// Host-provided visual data for one canvas item.
/// </summary>
public readonly record struct CanvasItemVisual(
    byte Blue,
    byte Green,
    byte Red,
    byte Alpha,
    string Label,
    string? Tooltip,
    CanvasItemFillMode FillMode,
    double OutlineThickness,
    double LabelSize);

/// <summary>
/// Supplies neutral visual data without exposing a host domain type.
/// </summary>
public interface ICanvasItemVisualProvider
{
    bool IsEnabled => true;

    long Revision => 0;

    int MaxItems { get; }

    bool CanProvide(ICanvasItem item);

    double GetPriority(ICanvasItem item);

    CanvasItemVisual GetVisual(ICanvasItem item);
}
