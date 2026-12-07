using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.App;

public partial class MainWindow
{
    private const string EmptyPixelReadout = "X —  Y —  Pixel —";
    private readonly Dictionary<CanvasControl, TextBlock> _panePixelReadouts = new();
    private DispatcherTimer? _pixelometerTimer;
    private CanvasControl? _pixelometerPane;

    private void AddPixelometer(Panel header, CanvasControl pane, UIElement pointerSurface, bool showDetails)
    {
        var foreground = (Brush)FindResource("PrimaryTextBrush");
        var text = new TextBlock
        {
            Text = EmptyPixelReadout,
            Foreground = foreground,
            FontFamily = new FontFamily("Cascadia Mono"),
            FontSize = 11,
            Width = 244,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(8, 3, 4, 3),
            VerticalAlignment = VerticalAlignment.Center
        };
        var details = new CheckBox
        {
            Content = "Pixel details",
            Foreground = foreground,
            IsChecked = showDetails,
            Margin = new Thickness(6, 3, 4, 3),
            VerticalAlignment = VerticalAlignment.Center
        };
        pane.ReadoutVisibility = showDetails ? Visibility.Visible : Visibility.Collapsed;
        details.Checked += (_, _) =>
        {
            pane.ReadoutVisibility = Visibility.Visible;
            if (_pixelometerPane == pane) QueuePixelometer(pane);
        };
        details.Unchecked += (_, _) => pane.ReadoutVisibility = Visibility.Collapsed;
        header.Children.Add(text);
        header.Children.Add(details);
        _panePixelReadouts.Add(pane, text);
        pane.FramePublished += OnPixelometerFramePublished;
        if (pointerSurface == pane)
        {
            pane.PointerMoved += OnPanePixelPointer;
            pane.PointerWheel += OnPanePixelPointer;
            pane.MouseLeave += OnPanePixelLeave;
        }
        else
        {
            pointerSurface.MouseMove += (_, _) => QueuePixelometer(pane);
            pointerSurface.MouseLeave += (_, _) => ClearPixelometer(pane);
        }
    }

    private void RemovePixelometer(CanvasControl pane)
    {
        ClearPixelometer(pane);
        pane.FramePublished -= OnPixelometerFramePublished;
        pane.PointerMoved -= OnPanePixelPointer;
        pane.PointerWheel -= OnPanePixelPointer;
        pane.MouseLeave -= OnPanePixelLeave;
        _panePixelReadouts.Remove(pane);
    }

    private void OnPixelometerFramePublished(object? sender, CanvasFrame frame)
    {
        if (sender is CanvasControl pane && pane == _pixelometerPane)
            QueuePixelometer(pane);
    }

    private void OnPanePixelPointer(object? sender, MouseEventArgs e)
    {
        if (sender is CanvasControl pane) QueuePixelometer(pane);
    }

    private void OnPanePixelLeave(object sender, MouseEventArgs e)
    {
        if (sender is CanvasControl pane) ClearPixelometer(pane);
    }

    private void QueuePixelometer(CanvasControl pane)
    {
        if (_lifetime.IsCancellationRequested || !_panePixelReadouts.ContainsKey(pane)) return;
        if (_pixelometerPane is { } previous && previous != pane) ClearPixelometer(previous);
        _pixelometerPane = pane;
        _pixelometerTimer ??= new DispatcherTimer(TimeSpan.FromMilliseconds(33), DispatcherPriority.Background,
            (_, _) => RefreshHoveredPixel(), Dispatcher);
        if (!_pixelometerTimer.IsEnabled) _pixelometerTimer.Start();
    }

    private void ClearPixelometer(CanvasControl pane, bool stopTracking = true)
    {
        if (stopTracking && _pixelometerPane == pane)
        {
            _pixelometerTimer?.Stop();
            _pixelometerPane = null;
        }
        if (_panePixelReadouts.TryGetValue(pane, out var text) && text.Text != EmptyPixelReadout)
            text.Text = EmptyPixelReadout;
        pane.SetPixelometerReadout("WORLD X --  Y --", "TILE --", "PIXEL --");
    }

    private void RefreshHoveredPixel()
    {
        _pixelometerTimer!.Stop();
        if (_pixelometerPane is not { SceneSource: { } source } pane ||
            !_panePixelReadouts.TryGetValue(pane, out var text)) return;

        if (!pane.TryProjectDisplayedPoint(pane.GetViewportPointer(), out var frame, out var world) ||
            frame is null)
        {
            ClearPixelometer(pane, stopTracking: false);
            return;
        }

        var camera = new CameraSnapshot(frame.Width / frame.Viewport.Width, frame.Height / frame.Viewport.Height, 0, 0);
        var mip = BackgroundTileMipPolicy.SelectMipLevel(camera);
        var coordinates = $"X {world.X:F1}  Y {world.Y:F1}";
        var tileLine = "TILE --";
        var valueLine = "PIXEL --";
        var value = "Pixel —";
        if (source.TryReadResidentPixel(world.X, world.Y, mip, out var sample))
        {
            var gray = _showSparseImageTiles ? sample.DisplayValue : sample.Background;
            value = sample.DisplayColor is { } color
                ? $"RGB {color.Red}, {color.Green}, {color.Blue}"
                : $"Gray {gray}";
            tileLine = sample.TileInfo;
            if (pane.ReadoutVisibility == Visibility.Visible)
                valueLine = $"{value} ({sample.TileId}) bg {sample.Background} + defect {sample.Defect}";
        }

        var line = $"{coordinates}  {value}";
        if (text.Text != line) text.Text = line;
        if (pane.ReadoutVisibility == Visibility.Visible)
            pane.SetPixelometerReadout($"WORLD {coordinates}", tileLine, valueLine);
    }
}
