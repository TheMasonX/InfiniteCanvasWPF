using System.Windows;

namespace InfiniteCanvas.Controls;

/// <summary>Link two views that use the same vertical world coordinates. The first view
/// supplies the initial range. Each view keeps its own horizontal camera, source, and layers.
/// Create the link after layout and dispose it when the host removes either pane.</summary>
public sealed class VerticalViewportLink : IDisposable
{
    private readonly CanvasControl _first;
    private readonly CanvasControl _second;
    private bool _updating;

    public VerticalViewportLink(CanvasControl first, CanvasControl second)
    {
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        if (ReferenceEquals(first, second)) throw new ArgumentException("Choose two distinct views.", nameof(second));
        _first = first;
        _second = second;
        Align(first, second);
        first.ViewportChanged += OnNavigation;
        second.ViewportChanged += OnNavigation;
        first.SizeChanged += OnResize;
        second.SizeChanged += OnResize;
    }

    private void OnNavigation(object? sender, EventArgs args)
    {
        if (ReferenceEquals(sender, _first)) Align(_first, _second);
        else Align(_second, _first);
    }

    private void OnResize(object sender, SizeChangedEventArgs args)
    {
        if (ReferenceEquals(sender, _first)) Align(_second, _first);
        else Align(_first, _second);
    }

    private void Align(CanvasControl source, CanvasControl target)
    {
        if (_updating || !source.ViewModel.HasScene) return;
        var size = source.GetViewportSize();
        if (size.Width <= 0 || size.Height <= 0) return;
        var region = source.ViewModel.Camera.GetViewportBounds(size.Width, size.Height);
        _updating = true;
        try
        {
            target.ShowVerticalRange(region.Y, region.Height);
        }
        finally
        {
            _updating = false;
        }
    }

    public void Dispose()
    {
        _first.ViewportChanged -= OnNavigation;
        _second.ViewportChanged -= OnNavigation;
        _first.SizeChanged -= OnResize;
        _second.SizeChanged -= OnResize;
    }
}
