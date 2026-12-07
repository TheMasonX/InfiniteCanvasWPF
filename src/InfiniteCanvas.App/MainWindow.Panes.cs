using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.App;

public partial class MainWindow
{
    private void AttachMapOverlays(CanvasControl pane)
    {
        var slits = new SlitOverlay(_materialReports);
        var edges = new WebEdgeOverlay(_materialReports);
        var layer = new Grid { IsHitTestVisible = false, ClipToBounds = true };
        layer.Children.Add(edges);
        var grid = new TileGridOverlay();
        layer.Children.Add(grid);
        layer.Children.Add(slits);
        pane.BackgroundOverlay = layer;
        _mapOverlays.Add(pane, (slits, edges, grid));
        foreach (var (visual, toggle) in new (FrameworkElement, CheckBox)[]
                 { (edges, ShowWebEdgesCheckBox), (slits, ShowSlitsCheckBox), (grid, ShowTileGridCheckBox) })
            visual.SetBinding(VisibilityProperty, new Binding("IsChecked") { Source = toggle, Converter = new BooleanToVisibilityConverter() });
        UpdateEdgeAppearance();
        pane.FramePublished += UpdateMapOverlays;
    }

    private void UpdateEdgeAppearance()
    {
        foreach (var (_, edges, _) in _mapOverlays.Values)
        {
            edges.ShowMissing = ShowMissingCheckBox.IsChecked == true;
            edges.OffwebBrush = FillOffwebCheckBox.IsChecked == true ? WebEdgeOverlay.DefaultFill : null;
            edges.InvalidateVisual();
        }
    }

    private void UpdateMapOverlays(object? sender, CanvasFrame frame)
    {
        var (slits, edges, grid) = _mapOverlays[(CanvasControl)sender!];
        slits.SetViewport(frame.Viewport);
        edges.SetViewport(frame.Viewport);
        grid.Commit(frame);
    }

    private void RegisterPane(CanvasControl pane)
    {
        pane.SceneSource = this;
        pane.ProviderSet = _sampleProviderSet;
        pane.FollowLiveIdleResumeEnabled = false;
        pane.ViewportChanged += OnCanvasViewportChanged;
        pane.SizeChanged += OnPaneResized;
        _paneInterest.Add(pane, _interestRegistry.Register());
        RegisterPaneRenderer(pane);
    }

    private void OnPaneResized(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || _lifetime.IsCancellationRequested) return;
        if (sender == DefectViewport && _selectionOwner?.SelectedItem is { } item)
            FocusDetail(item);
        OnCanvasViewportChanged(sender, EventArgs.Empty);
    }

    private void FocusDetail(ICanvasItem item)
    {
        var bounds = item.Bounds;
        var pad = Math.Max(1, Math.Max(bounds.Width, bounds.Height) * 0.2);
        DefectViewport.ShowWorldRegion(new SpatialBounds(bounds.X - pad, bounds.Y - pad,
            bounds.Width + 2 * pad, bounds.Height + 2 * pad));
    }

    private void ClearDetail()
    {
        _selectionOwner = null;
        _publishedPanes.Remove(DefectViewport);
        DefectViewport.Visibility = Visibility.Hidden;
        DefectViewport.ClearFrame();
        DefectViewport.SceneSource = this;
        DefectCaption.Text = string.Empty;
        DefectPrompt.Visibility = Visibility.Visible;
    }

    private void OnPaneVisibilityChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not CanvasControl pane || !_paneInterest.TryGetValue(pane, out var interest) ||
            _lifetime.IsCancellationRequested) return;

        if (pane.IsVisible)
        {
            OnCanvasViewportChanged(pane, EventArgs.Empty);
            return;
        }

        SuspendPane(pane, interest);
    }

    private void OnPaneAttached(object sender, RoutedEventArgs e) =>
        OnCanvasViewportChanged(sender, EventArgs.Empty);

    private void OnPaneDetached(object sender, RoutedEventArgs e)
    {
        if (sender is not CanvasControl pane || !_paneInterest.TryGetValue(pane, out var interest) ||
            _lifetime.IsCancellationRequested) return;

        SuspendPane(pane, interest);
    }

    private void SuspendPane(CanvasControl pane, ViewportInterestRegistry.View interest)
    {
        ClearPixelometer(pane);
        if (_paneRenderActions.TryGetValue(pane, out var renderer)) renderer.Sequence.Advance();
        _publishedPanes.Remove(pane);
        interest.Publish(ViewportInterestSet.Empty);
    }

    private void OnAddViewport(object sender, RoutedEventArgs e) => AddMap();

    private void AddMap(int? viewIndex = null, bool follow = false)
    {
        if (MapGrid.Children.Count >= CanvasUserSettings.MaxViewports) return;
        var pane = new CanvasControl { Margin = new Thickness(2, 0, 0, 0), ReadoutVisibility = Visibility.Collapsed };
        RegisterPane(pane);
        AttachMapOverlays(pane);
        foreach (var property in new[] { CanvasControl.SelectionColorProperty, CanvasControl.SelectionThicknessProperty,
                     CanvasControl.SelectionShapeProperty, CanvasControl.AnimateSelectionProperty })
            pane.SetBinding(property, new Binding(property.Name) { Source = CanvasSurface });
        pane.SelectionChanged += OnCanvasSelectionChanged;
        var primarySize = CanvasSurface.GetViewportSize();
        var initial = CanvasSurface.ViewModel.Camera.GetViewportBounds(primarySize.Width, primarySize.Height);
        var host = new DockPanel();
        host.Children.Add(pane);
        AddSelector(host, pane, viewIndex ?? MapGrid.Children.Count % _viewNumbers.Count);
        pane.SetFollowLiveEnd(follow);
        MapGrid.Children.Add(host);
        MapGrid.Columns = Math.Min(2, MapGrid.Children.Count);
        pane.SetSceneBounds(_sceneBounds);
        _ = Dispatcher.InvokeAsync(() =>
        {
            if (_paneInterest.ContainsKey(pane) && pane.IsLoaded)
                pane.ShowWorldRegion(initial, false);
        }, System.Windows.Threading.DispatcherPriority.Loaded);
        RemoveViewportButton.IsEnabled = true;
        AddViewportButton.IsEnabled = MapGrid.Children.Count < CanvasUserSettings.MaxViewports;
        OnCanvasViewportChanged(pane, EventArgs.Empty);
    }

    private void OnRemoveViewport(object sender, RoutedEventArgs e)
    {
        if (MapGrid.Children.Count <= 1) return;
        var host = (DockPanel)MapGrid.Children[MapGrid.Children.Count - 1];
        var pane = (CanvasControl)host.Children[1];
        _selectors.Remove(pane);
        RemovePixelometer(pane);
        _mapOverlays.Remove(pane);
        pane.FramePublished -= UpdateMapOverlays;
        pane.SetSelection(null);
        pane.SelectionChanged -= OnCanvasSelectionChanged;
        pane.ViewportChanged -= OnCanvasViewportChanged;
        pane.SizeChanged -= OnPaneResized;
        pane.IsVisibleChanged -= OnPaneVisibilityChanged;
        pane.Loaded -= OnPaneAttached;
        pane.Unloaded -= OnPaneDetached;
        _paneInterest.Remove(pane, out var registration);
        registration!.Dispose();
        _publishedPanes.Remove(pane);
        _paneTileRevisions.Remove(pane);
        SafeAsyncEventHandler.Handle(() => RetireRemovedPaneAsync(pane), ReportAsyncEventFailure, "viewport retirement");
        pane.DetachFrameShell();
        MapGrid.Children.Remove(host);
        AddViewportButton.IsEnabled = true;
        MapGrid.Columns = Math.Min(2, MapGrid.Children.Count);
        RemoveViewportButton.IsEnabled = MapGrid.Children.Count > 1;
        OnCanvasViewportChanged(CanvasSurface, EventArgs.Empty);
    }
}
