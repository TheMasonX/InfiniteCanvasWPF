using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl
{
    private readonly ICanvasSelectionOutlineAnimator _selectionOutlineAnimator = new MarchingDashCanvasSelectionOutlineAnimator();
    private readonly Dictionary<string, CanvasAnnotationOverlayState> _annotationOverlayStates = new(StringComparer.Ordinal);
    private readonly Stack<CanvasAnnotationOverlayState> _detachedAnnotationOverlayStates = [];
    private readonly Dictionary<(byte Blue, byte Green, byte Red, byte Alpha), SolidColorBrush> _annotationOutlineBrushes = new();
    private readonly Dictionary<(CanvasItemFillMode Mode, byte Blue, byte Green, byte Red, byte Alpha), Brush> _annotationFillBrushes = new();
    private IReadOnlyList<ICanvasItem>? _lastAnnotationItems;
    private AnnotationLayout? _lastAnnotationLayout;
    private ICanvasItemVisualProvider? _lastAnnotationProvider;
    private readonly record struct AnnotationLayout(
        SpatialBounds Viewport, int Width, int Height, string? SelectionId, long ProviderRevision);
    private int _annotationUpdateVersion;

    private const int MaxDetachedAnnotationOverlayStates = 256;
    private const int SelectedAnnotationZIndex = int.MaxValue;

    private void UpdateAnnotationLayer(
        IReadOnlyList<ICanvasItem> items,
        SpatialBounds viewport,
        int frameWidth,
        int frameHeight)
    {
        if (_annotationLayer is null || ProviderSet?.AnnotationVisualProvider is not { IsEnabled: true } provider)
        {
            ClearAnnotationLayer();
            return;
        }

        var displayedItems = items
            .Where(provider.CanProvide)
            .Where(item => provider.GetSeverity(item) <= provider.MaximumSeverity)
            .OrderByDescending(provider.GetPriority)
            .ThenBy(item => item.Id, StringComparer.Ordinal)
            .Take(Math.Max(0, provider.MaxItems))
            .ToArray();

        var layout = new AnnotationLayout(viewport, frameWidth, frameHeight, SelectedItem?.Id, provider.Revision);
        if (ReferenceEquals(provider, _lastAnnotationProvider) && _lastAnnotationLayout == layout
            && AreEquivalentAnnotationItems(_lastAnnotationItems, displayedItems))
        {
            foreach (var state in _annotationOverlayStates.Values)
            {
                RegisterItemVisual(state.Element, state.TooltipContent);
            }

            return;
        }

        var sameProvider = ReferenceEquals(provider, _lastAnnotationProvider)
            && _lastAnnotationLayout?.ProviderRevision == layout.ProviderRevision;
        var updateVersion = unchecked(++_annotationUpdateVersion);
        foreach (var item in displayedItems)
        {
            var topLeft = Project(item.Bounds.X, item.Bounds.Y, viewport, frameWidth, frameHeight);
            var width = item.Bounds.Width / viewport.Width * frameWidth;
            var height = item.Bounds.Height / viewport.Height * frameHeight;
            if (width <= 0 || height <= 0)
            {
                continue;
            }

            if (!_annotationOverlayStates.TryGetValue(item.Id, out var state))
            {
                if (_detachedAnnotationOverlayStates.TryPop(out state))
                {
                    state.Rebind(item);
                }
                else
                {
                    state = CreateAnnotationOverlayState(item);
                }

                _annotationOverlayStates.Add(item.Id, state);
            }

            if (!sameProvider || !ReferenceEquals(state.Item, item) || state.Visual is null)
            {
                state.Visual = provider.GetVisual(item);
            }
            var visual = state.Visual.Value;
            var color = (visual.Blue, visual.Green, visual.Red, visual.Alpha);
            state.LastSeenVersion = updateVersion;
            state.Item = item;
            state.Element.Tag = item;
            state.Element.Width = width;
            state.Element.Height = height;
            state.Outline.Width = width;
            state.Outline.Height = height;
            state.Outline.Stroke = GetOutlineBrush(color);
            state.Outline.Fill = GetFillBrush(visual.FillMode, color);
            state.Outline.StrokeThickness = visual.OutlineThickness;
            state.TooltipContent = visual.Tooltip;
            Canvas.SetZIndex(
                state.Element,
                item.Id == SelectedItem?.Id ? SelectedAnnotationZIndex : 0);

            if (state.Element.Parent != _annotationLayer)
            {
                _annotationLayer.Children.Add(state.Element);
            }

            RegisterItemVisual(state.Element, state.TooltipContent);
            Canvas.SetLeft(state.Element, topLeft.X);
            Canvas.SetTop(state.Element, topLeft.Y);
            UpdateAnnotationLabel(state, visual.Label, topLeft, visual.LabelSize);

            if (item.Id == SelectedItem?.Id)
            {
                if (!state.IsSelected)
                {
                    _selectionOutlineAnimator.Apply(state.Outline);
                    state.IsSelected = true;
                }
            }
            else if (state.IsSelected)
            {
                _selectionOutlineAnimator.Clear(state.Outline);
                state.IsSelected = false;
            }
        }

        foreach (var pair in _annotationOverlayStates.ToArray())
        {
            if (pair.Value.LastSeenVersion == updateVersion)
            {
                continue;
            }

            UnregisterItemVisual(pair.Value.Element);
            if (pair.Value.IsSelected)
            {
                _selectionOutlineAnimator.Clear(pair.Value.Outline);
            }

            if (pair.Value.Element.Parent == _annotationLayer)
            {
                _annotationLayer.Children.Remove(pair.Value.Element);
            }

            if (pair.Value.LabelPanel?.Parent == _annotationLayer)
            {
                _annotationLayer.Children.Remove(pair.Value.LabelPanel);
            }

            pair.Value.PrepareForPool();
            if (_detachedAnnotationOverlayStates.Count < MaxDetachedAnnotationOverlayStates)
            {
                _detachedAnnotationOverlayStates.Push(pair.Value);
            }

            _annotationOverlayStates.Remove(pair.Key);
        }

        _lastAnnotationItems = displayedItems;
        _lastAnnotationLayout = layout;
        _lastAnnotationProvider = provider;
    }

    private void ClearAnnotationLayer()
    {
        _lastAnnotationItems = null;
        _lastAnnotationLayout = null;
        _lastAnnotationProvider = null;
        if (_annotationLayer is null)
        {
            return;
        }

        foreach (var state in _annotationOverlayStates.Values)
        {
            UnregisterItemVisual(state.Element);
            if (state.IsSelected)
            {
                _selectionOutlineAnimator.Clear(state.Outline);
            }

            state.PrepareForPool();
            if (_detachedAnnotationOverlayStates.Count < MaxDetachedAnnotationOverlayStates)
            {
                _detachedAnnotationOverlayStates.Push(state);
            }
        }

        _annotationOverlayStates.Clear();
        _annotationLayer.Children.Clear();
    }

    private static bool AreEquivalentAnnotationItems(
        IReadOnlyList<ICanvasItem>? previous,
        IReadOnlyList<ICanvasItem> current)
    {
        if (ReferenceEquals(previous, current))
        {
            return true;
        }

        if (previous is null || previous.Count != current.Count)
        {
            return false;
        }

        for (var i = 0; i < current.Count; i++)
        {
            if (!ReferenceEquals(previous[i], current[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static ScreenPoint Project(double worldX, double worldY, SpatialBounds viewport, int width, int height) =>
        new((worldX - viewport.X) / viewport.Width * width, (worldY - viewport.Y) / viewport.Height * height);

    private CanvasAnnotationOverlayState CreateAnnotationOverlayState(ICanvasItem item)
    {
        var outline = new Rectangle
        {
            SnapsToDevicePixels = true,
            StrokeDashCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round
        };
        return new CanvasAnnotationOverlayState(new Border
        {
            Background = Brushes.Transparent,
            Child = outline,
            Tag = item
        }, outline, item);
    }

    private void UpdateAnnotationLabel(CanvasAnnotationOverlayState state, string label, ScreenPoint topLeft, double labelSize)
    {
        if (_annotationLayer is not { } annotationLayer)
        {
            return;
        }

        if (string.IsNullOrEmpty(label))
        {
            if (state.LabelPanel?.Parent == annotationLayer)
            {
                annotationLayer.Children.Remove(state.LabelPanel);
            }

            return;
        }

        if (state.LabelPanel is null || state.LabelText is null)
        {
            state.LabelText = new TextBlock
            {
                Foreground = Brushes.Black,
                FontFamily = new FontFamily("Consolas"),
                FontWeight = FontWeights.SemiBold,
                TextAlignment = TextAlignment.Left
            };
            state.LabelPanel = new Border
            {
                Background = Brushes.WhiteSmoke,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(4, 1, 4, 1),
                Child = state.LabelText
            };
        }

        state.LabelText.Text = label;
        state.LabelText.FontSize = labelSize;
        if (state.LabelPanel is { } labelPanel && labelPanel.Parent != annotationLayer)
        {
            annotationLayer.Children.Add(labelPanel);
        }

        Canvas.SetLeft(state.LabelPanel, topLeft.X);
        Canvas.SetTop(state.LabelPanel, topLeft.Y - 22);
    }

    private SolidColorBrush GetOutlineBrush((byte Blue, byte Green, byte Red, byte Alpha) color)
    {
        if (_annotationOutlineBrushes.TryGetValue(color, out var brush))
        {
            return brush;
        }

        brush = CreateFrozenBrush(Color.FromArgb(color.Alpha, color.Red, color.Green, color.Blue));
        _annotationOutlineBrushes.Add(color, brush);
        return brush;
    }

    private Brush GetFillBrush(CanvasItemFillMode mode, (byte Blue, byte Green, byte Red, byte Alpha) color)
    {
        if (mode == CanvasItemFillMode.Outline)
        {
            return Brushes.Transparent;
        }

        var key = (mode, color.Blue, color.Green, color.Red, color.Alpha);
        if (_annotationFillBrushes.TryGetValue(key, out var brush))
        {
            return brush;
        }

        var alpha = mode == CanvasItemFillMode.Fill ? (byte)220 : (byte)64;
        brush = CreateFrozenBrush(Color.FromArgb(alpha, color.Red, color.Green, color.Blue));
        _annotationFillBrushes.Add(key, brush);
        return brush;
    }

    private static SolidColorBrush CreateFrozenBrush(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}

internal sealed class CanvasAnnotationOverlayState(Border element, Rectangle outline, ICanvasItem item)
{
    public Border Element { get; } = element;

    public Rectangle Outline { get; } = outline;

    public ICanvasItem Item { get; set; } = item;

    public CanvasItemVisual? Visual { get; set; }

    public string? TooltipContent { get; set; }

    public Border? LabelPanel { get; set; }

    public TextBlock? LabelText { get; set; }

    public int LastSeenVersion { get; set; }

    public bool IsSelected { get; set; }

    public void Rebind(ICanvasItem item)
    {
        Item = item;
        Element.Tag = item;
        Element.Width = 0;
        Element.Height = 0;
        Outline.Stroke = null;
        Outline.Fill = null;
        Outline.StrokeThickness = 0;
        LastSeenVersion = 0;
        IsSelected = false;
    }

    public void PrepareForPool()
    {
        Item = null!;
        Visual = null;
        TooltipContent = null;
        Element.Tag = null;
        Element.Width = 0;
        Element.Height = 0;
        Outline.Stroke = null;
        Outline.Fill = null;
        Outline.StrokeThickness = 0;
        LastSeenVersion = 0;
        IsSelected = false;
        if (LabelText is not null)
        {
            LabelText.Text = string.Empty;
        }

        if (LabelPanel is not null)
        {
            Canvas.SetLeft(LabelPanel, 0);
            Canvas.SetTop(LabelPanel, 0);
        }
    }
}
