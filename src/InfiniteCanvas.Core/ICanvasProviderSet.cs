namespace InfiniteCanvas.Core;

/// <summary>
/// Supplies host-owned providers to the reusable canvas boundary.
/// </summary>
public interface ICanvasProviderSet
{
    IReadOnlyList<ICanvasLabelProvider> AnnotationLabelProviders { get; }

    ICanvasItemVisualProvider? AnnotationVisualProvider { get; }
}

/// <summary>
/// Provides annotation label priority and text without exposing a domain type.
/// </summary>
public interface ICanvasLabelProvider
{
    string Id { get; }

    string DisplayName { get; }

    bool CanProvide(ICanvasItem item);

    double GetPriority(ICanvasItem item);

    string GetLabelText(ICanvasItem item);
}