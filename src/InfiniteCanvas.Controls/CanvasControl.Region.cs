using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl
{
    public SpatialBounds? SelectedRegion { get; private set; }

    public event EventHandler<CanvasRegionChangedEventArgs>? RegionChanged;

    private void CommitRegion(SpatialBounds? region)
    {
        if (SelectedRegion == region) return;
        var previous = SelectedRegion;
        SelectedRegion = region;
        RegionChanged?.Invoke(this, new CanvasRegionChangedEventArgs(previous, region));
    }

    private SpatialBounds _regionViewport;
    private SpatialBounds? _regionPreview;
    private Point? _regionStart;
    private Point _fixedCorner;
    private bool _editingCorner;

    private Point ToWorld(Point point) => new(
        _regionViewport.X + point.X / RegionLayer.ActualWidth * _regionViewport.Width,
        _regionViewport.Y + point.Y / RegionLayer.ActualHeight * _regionViewport.Height);

    private Point ToScreen(double x, double y) => new(
        (x - _regionViewport.X) / _regionViewport.Width * RegionLayer.ActualWidth,
        (y - _regionViewport.Y) / _regionViewport.Height * RegionLayer.ActualHeight);

    private bool CanProjectRegion => _regionViewport.Width > 0 && _regionViewport.Height > 0
        && RegionLayer.ActualWidth > 0 && RegionLayer.ActualHeight > 0;

    internal bool BeginRegionDrag(Point pointer, bool edit)
    {
        if (!CanProjectRegion) return false;

        _fixedCorner = ToWorld(pointer);
        if (edit)
        {
            if (SelectedRegion is not { } bounds) return false;
            var nearest = double.PositiveInfinity;
            var found = false;
            foreach (var x in new[] { bounds.X, bounds.Right })
            foreach (var y in new[] { bounds.Y, bounds.Bottom })
            {
                var distance = (ToScreen(x, y) - pointer).Length;
                if (distance >= nearest) continue;
                nearest = distance;
                found = true;
                _fixedCorner = new Point(x == bounds.X ? bounds.Right : bounds.X,
                    y == bounds.Y ? bounds.Bottom : bounds.Y);
            }
            if (!found) return false;
        }

        _regionStart = pointer;
        _editingCorner = edit;
        return true;
    }

    internal void UpdateRegionDrag(Point pointer)
    {
        if (_regionStart is not { } start) return;
        if (!CanProjectRegion)
        {
            CancelRegionDrag();
            return;
        }
        if (!_editingCorner && _regionPreview is null && Math.Abs(pointer.X - start.X) < SystemParameters.MinimumHorizontalDragDistance
            && Math.Abs(pointer.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var rect = new Rect(_fixedCorner, ToWorld(pointer));
        _regionPreview = new SpatialBounds(rect.X, rect.Y, rect.Width, rect.Height);
        ShowRegion(_regionPreview);
    }

    internal void EndRegionDrag(Point pointer)
    {
        if (_regionStart is null) return;
        UpdateRegionDrag(pointer);
        if (_regionStart is not null) CommitRegion(_regionPreview);
        CancelRegionDrag();
    }

    private void CancelRegionDrag()
    {
        _regionPreview = null;
        _regionStart = null;
        ShowRegion(SelectedRegion);
    }

    private void ShowRegion(SpatialBounds? region)
    {
        if (region is not { } bounds || !CanProjectRegion)
        {
            RegionOutline.Visibility = Visibility.Collapsed;
            return;
        }

        var start = ToScreen(bounds.X, bounds.Y);
        var end = ToScreen(bounds.Right, bounds.Bottom);
        Canvas.SetLeft(RegionOutline, start.X);
        Canvas.SetTop(RegionOutline, start.Y);
        RegionOutline.Width = end.X - start.X;
        RegionOutline.Height = end.Y - start.Y;
        RegionOutline.Visibility = Visibility.Visible;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && IsKeyboardFocused && Keyboard.Modifiers == ModifierKeys.None && e.Key is Key.Up or Key.Down)
        {
            NotifyManualNavigation();
            CycleSelection(e.Key == Key.Down);
            e.Handled = true;
        }
    }

    private static (double Y, double X, string Id) CenterKey(ICanvasItem item) =>
        (item.Bounds.Y + item.Bounds.Height / 2, item.Bounds.X + item.Bounds.Width / 2, item.Id);

    private static int CompareCenters(ICanvasItem a, ICanvasItem b)
    {
        var left = CenterKey(a);
        var right = CenterKey(b);
        var order = left.Y.CompareTo(right.Y);
        if (order == 0) order = left.X.CompareTo(right.X);
        return order == 0 ? string.CompareOrdinal(left.Id, right.Id) : order;
    }

    internal void CycleSelection(bool forward)
    {
        if (SceneSource is not { } source) return;
        var bounds = SelectedRegion ?? source.SceneBounds;
        ICanvasItem? next = null;
        ICanvasItem? wrap = null;
        foreach (var item in source.QueryVisible(bounds))
        {
            var center = CenterKey(item);
            if (center.X < bounds.X || center.X > bounds.Right || center.Y < bounds.Y || center.Y > bounds.Bottom)
                continue;

            bool Earlier(ICanvasItem other) => forward ? CompareCenters(item, other) < 0 : CompareCenters(item, other) > 0;
            if (wrap is null || Earlier(wrap)) wrap = item;
            if (SelectedItem is { } selected && (forward ? CompareCenters(item, selected) <= 0 : CompareCenters(item, selected) >= 0))
                continue;
            if (next is null || Earlier(next)) next = item;
        }

        next ??= wrap;
        if (next is not null)
        {
            var center = CenterKey(next);
            var point = ViewModel.Camera.WorldToScreen(center.X, center.Y);
            var size = GetViewportSize();
            if (size.Width > 0 && size.Height > 0 &&
                (point.X < 0 || point.Y < 0 || point.X >= size.Width || point.Y >= size.Height))
            {
                ViewModel.Pan(size.Width / 2 - point.X, size.Height / 2 - point.Y, size.Width, size.Height);
                RefreshScrollbars();
                ViewportChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        SetSelection(next);
    }
}

public sealed class CanvasRegionChangedEventArgs(SpatialBounds? previous, SpatialBounds? region) : EventArgs
{
    public SpatialBounds? Previous { get; } = previous;
    public SpatialBounds? Region { get; } = region;
}
