using System.Windows;
using System.Windows.Controls;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl
{
    private readonly Decorator _backgroundOverlayHost = new() { ClipToBounds = true };

    public static readonly DependencyProperty BackgroundOverlayProperty = DependencyProperty.Register(
        nameof(BackgroundOverlay), typeof(UIElement), typeof(CanvasControl),
        new PropertyMetadata(null, (owner, args) =>
            ((CanvasControl)owner)._backgroundOverlayHost.Child = (UIElement?)args.NewValue));

    /// <summary>Host content in frame coordinates, below the annotation layer.</summary>
    public UIElement? BackgroundOverlay
    {
        get => (UIElement?)GetValue(BackgroundOverlayProperty);
        set => SetValue(BackgroundOverlayProperty, value);
    }

    private readonly Decorator _foregroundOverlayHost = new() { ClipToBounds = true };

    public static readonly DependencyProperty ForegroundOverlayProperty = DependencyProperty.Register(
        nameof(ForegroundOverlay), typeof(UIElement), typeof(CanvasControl),
        new PropertyMetadata(null, (owner, args) =>
            ((CanvasControl)owner)._foregroundOverlayHost.Child = (UIElement?)args.NewValue));

    /// <summary>Host content in frame coordinates, above the annotation layer.</summary>
    public UIElement? ForegroundOverlay
    {
        get => (UIElement?)GetValue(ForegroundOverlayProperty);
        set => SetValue(ForegroundOverlayProperty, value);
    }

    private void SetOverlayVisibility(Visibility visibility)
    {
        _backgroundOverlayHost.Visibility = visibility;
        _foregroundOverlayHost.Visibility = visibility;
    }
}
