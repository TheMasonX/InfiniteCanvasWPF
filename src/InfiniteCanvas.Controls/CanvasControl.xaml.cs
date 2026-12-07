using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using InfiniteCanvas.Core;
using InfiniteCanvas.ViewModels;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl : UserControl
{
    private const double _mouseWheelZoomDelta = 1.2;

    private const double _panExponent = 1.8;
    private const double _panDeadZone = 1;
    private const double _panScale = 0.1;
    private const double _panGain = 0.075;
    private const double _maxAnchorPanStepFraction = 0.1875;

    private double _pendingWheelPan;
    private long _lastWheelFrame;
    private Point? _lastPointerPosition;
    private Point _pointerDownPosition;
    private bool _pointerMovedDuringDrag;
    private Cursor? _gestureCursor;
    private Cursor? _previousCursor;
    private Point? _anchorPanOrigin;
    private Point _anchorPanPointer;
    private bool _anchorPanAwaitingFrame;
    private double _pendingAnchorPanX;
    private double _pendingAnchorPanY;
    private bool _pointerPanAwaitingFrame;
    private double _pendingPointerPanX;
    private double _pendingPointerPanY;
    private bool _scrollbarAwaitingFrame;
    private ViewportScrollbarAxis? _pendingScrollbarAxis;
    private double? _pendingScrollbarPosition;
    private ViewportScrollbarAxis? _scrollbarDragAxis;
    private double _scrollbarDragPointerOffset;
    private readonly DispatcherTimer _anchorPanTimer;

    public CanvasControl()
    {
        InitializeComponent();
        ViewModel = new CanvasViewModel();
        _anchorPanTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), System.Windows.Threading.DispatcherPriority.Input, OnAnchorPanTick, Dispatcher)
        {
            IsEnabled = false
        };
        _followLiveIdleTimer.Tick += OnFollowLiveIdleTimerTick;
        Loaded += (_, _) => ConnectLiveSource();
        Unloaded += (_, _) => DisconnectLiveSource();
        ViewportHost.LostMouseCapture += OnGestureCaptureLost;
        HorizontalScrollbarThumb.LostMouseCapture += OnGestureCaptureLost;
        VerticalScrollbarThumb.LostMouseCapture += OnGestureCaptureLost;
        Unloaded += OnControlUnloaded;
    }

    public CanvasViewModel ViewModel { get; }

    /// <summary>
    /// Injected scene content source (ICW-312, ADR-0007). The host supplies
    /// this dependency property so the control never touches a generic
    /// spatial index or an application data type. It is the single item-query
    /// authority (ICW-316A F-001); the parameterless constructor stays for
    /// XAML and designer support.
    /// </summary>
    public static readonly DependencyProperty SceneSourceProperty = DependencyProperty.Register(
        nameof(SceneSource),
        typeof(ICanvasSceneSource),
        typeof(CanvasControl),
        new PropertyMetadata(null, OnSceneSourceChanged));

    public ICanvasSceneSource? SceneSource
    {
        get => (ICanvasSceneSource?)GetValue(SceneSourceProperty);
        set => SetValue(SceneSourceProperty, value);
    }

    /// <summary>
    /// Host-owned providers for annotation labels and related display policy.
    /// </summary>
    public static readonly DependencyProperty ProviderSetProperty = DependencyProperty.Register(
        nameof(ProviderSet),
        typeof(ICanvasProviderSet),
        typeof(CanvasControl),
        new PropertyMetadata(null));

    public ICanvasProviderSet? ProviderSet
    {
        get => (ICanvasProviderSet?)GetValue(ProviderSetProperty);
        set => SetValue(ProviderSetProperty, value);
    }

    // Method-based public surface (ICW-319). No raw element or overlay canvas
    // escapes the control; the host composes visuals through explicit methods.
    // This is the library public face for the ICW-316 extraction.

    /// <summary>
    /// Sets the loading overlay text and visibility. The overlay is centered
    /// by layout, so no host-side position is required (ICW-319).
    /// </summary>
    public void SetLoadingState(string? text, bool visible)
    {
        LoadingOverlay.Text = text ?? "BUILDING INITIAL SNAPSHOT";
        LoadingOverlay.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
        _loadingVisible = visible;
    }

    /// <summary>True while the loading overlay is visible.</summary>
    public bool IsLoadingVisible => _loadingVisible;

    /// <summary>Shows or hides the indeterminate busy indicator.</summary>
    public void SetBusyIndicatorVisible(bool visible)
    {
        RenderBusyBar.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Sets the pixelometer readout lines in one call.</summary>
    public void SetPixelometerReadout(string world, string tile, string value)
    {
        if (PixelometerWorldText.Text != world) PixelometerWorldText.Text = world;
        if (PixelometerTileText.Text != tile) PixelometerTileText.Text = tile;
        if (PixelometerValueText.Text != value) PixelometerValueText.Text = value;
    }

    /// <summary>Maps a point in viewport coordinates to the material in the accepted frame.</summary>
    public bool TryProjectDisplayedPoint(Point viewportPoint, out CanvasFrame? frame, out ScreenPoint world)
    {
        frame = _hitTestFrame;
        world = default;
        if (frame is null || frame.Viewport.Width <= 0 || frame.Viewport.Height <= 0 ||
            !IsVisible || FramePresenter.ActualWidth <= 0 || FramePresenter.ActualHeight <= 0) return false;
        var point = ViewportHost.TranslatePoint(viewportPoint, FramePresenter);
        if (!double.IsFinite(point.X) || !double.IsFinite(point.Y) || point.X < 0 || point.Y < 0 ||
            point.X >= FramePresenter.ActualWidth || point.Y >= FramePresenter.ActualHeight) return false;

        var (x, y) = frame.RasterToWorld(point.X / FramePresenter.ActualWidth * frame.Width,
            point.Y / FramePresenter.ActualHeight * frame.Height);
        world = new ScreenPoint(x, y);
        return true;
    }

    /// <summary>Clears the host-composed overlays and resets the readouts.</summary>
    public void ClearFrame()
    {
        _hitTestFrame = null;
        ClearRegisteredItemVisuals();
        _tooltipCache.Clear();
        SetOverlayVisibility(Visibility.Collapsed);
        ClearAnnotationLayer();
        CancelRegionDrag();
        CommitRegion(null);
        ShowRegion(null);
        SetSelection(null);
        SetPixelometerReadout("WORLD X --  Y --", "TILE --", "PIXEL --");
    }

    public void RegisterItemVisual(FrameworkElement visual, string? tooltipContent)
    {
        ArgumentNullException.ThrowIfNull(visual);
        RecordTooltipChange(visual);
        DeferredCanvasToolTip? tooltip = null;
        if (tooltipContent is null)
        {
            visual.ToolTip = null;
            _tooltipCache.Remove(visual);
        }
        else if (!_tooltipCache.TryGetValue(visual, out var cachedTooltip)
            || !String.Equals(cachedTooltip.Content, tooltipContent, StringComparison.Ordinal))
        {
            tooltip = new DeferredCanvasToolTip(tooltipContent);
            _tooltipCache[visual] = tooltip;
        }
        else
        {
            tooltip = cachedTooltip;
        }

        visual.ToolTip = tooltip;
        _registeredItemVisuals.Add(visual);
    }

    public void UnregisterItemVisual(FrameworkElement visual)
    {
        ArgumentNullException.ThrowIfNull(visual);
        RecordTooltipChange(visual);
        visual.ToolTip = null;
        _registeredItemVisuals.Remove(visual);
        _tooltipCache.Remove(visual);
    }

    private void ClearRegisteredItemVisuals()
    {
        foreach (var visual in _registeredItemVisuals)
        {
            visual.ToolTip = null;
        }

        _registeredItemVisuals.Clear();
    }

    private void RecordTooltipChange(FrameworkElement visual)
    {
        if (_pendingTooltips is not { } changes || changes.ContainsKey(visual)) return;
        _tooltipCache.TryGetValue(visual, out var cached);
        changes.Add(visual, new TooltipRegistration(visual.ToolTip, cached, _registeredItemVisuals.Contains(visual)));
    }

    private void RestoreTooltipChanges()
    {
        if (_pendingTooltips is not { } changes) return;
        foreach (var (visual, original) in changes)
        {
            visual.ToolTip = original.ToolTip;
            if (original.Cached is not null) _tooltipCache[visual] = original.Cached;
            else _tooltipCache.Remove(visual);
            if (original.Registered) _registeredItemVisuals.Add(visual);
            else _registeredItemVisuals.Remove(visual);
        }
    }

    /// <summary>Applies a viewport size to the camera view model.</summary>
    public void SetViewportSize(double width, double height)
    {
        ViewModel.ApplyViewportSize(width, height);
        UpdateViewportScrollbars();
    }

    /// <summary>Converts a mouse event position to viewport coordinates.</summary>
    public Point GetViewportPointer(MouseEventArgs e) => e.GetPosition(ViewportHost);

    public Point GetViewportPointer() => Mouse.GetPosition(ViewportHost);

    /// <summary>Current viewport size in device-independent units.</summary>
    public Size GetViewportSize() => new(ViewportHost.ActualWidth, ViewportHost.ActualHeight);

    internal Canvas? AnnotationLayer => _annotationLayer;

    // Persistent frame shell (ICW-317 pattern, owned by the control since
    // ICW-315). The shell attaches to the Viewbox once; each frame only swaps
    // Image.Source, so the visible frame has no teardown gap to flash black.
    private Grid? _frameShell;
    private Image? _frameImage;
    private Canvas? _annotationLayer;
    private readonly HashSet<FrameworkElement> _registeredItemVisuals = [];
    private readonly Dictionary<FrameworkElement, DeferredCanvasToolTip> _tooltipCache = [];
    private Dictionary<FrameworkElement, TooltipRegistration>? _pendingTooltips;
    private readonly record struct TooltipRegistration(object? ToolTip, DeferredCanvasToolTip? Cached, bool Registered);
    private bool _rasterVisible = true;
    private bool _loadingVisible;

    /// <summary>
    /// Highest frame revision displayed so far (ICW-328). Starts at the
    /// minimum so a host's first frame, even with the default revision of
    /// zero, is accepted.
    /// </summary>
    private CanvasFrameIdentity? _lastPublishedIdentity;

    /// <summary>
    /// Show or hide the raster Image element without rebuilding the shell.
    /// The host drives this from its layer-visibility settings.
    /// </summary>
    public bool RasterVisible
    {
        get => _rasterVisible;
        set
        {
            _rasterVisible = value;
            if (_frameImage is not null)
            {
                _frameImage.Visibility = value ? Visibility.Visible : Visibility.Collapsed;
            }
        }
    }

    public event EventHandler? ViewportChanged;
    public event MouseEventHandler? PointerMoved;
    public event MouseWheelEventHandler? PointerWheel;
    public event EventHandler<CanvasFrame>? FrameLayersPublishing;
    public event EventHandler<CanvasFrame>? FramePublished;
    public event EventHandler<CanvasSelectionChangedEventArgs>? SelectionChanged;

    public ICanvasItem? SelectedItem { get; private set; }

    /// <summary>
    /// Publishes a rendered frame across the canvas boundary (ICW-315,
    /// ADR-0007). The canvas displays the frozen raster and applies the frame
    /// state to its view model. It never touches the raster's backing memory
    /// section, so the zero-copy handoff stays intact. The host composes its
    /// layers through <see cref="FrameLayersPublishing"/>.
    /// </summary>
    public void PublishFrame(CanvasFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        // Stale-frame guard (ICW-328): the host may race render requests and
        // publish an out-of-order frame. Revision is the host render-request
        // version; a frame older than the last one displayed is stale and must
        // not overwrite newer frame state. Equal revisions are accepted as an
        // idempotent republish of the same frame.
        // A named scene source is authoritative even before its first frame arrives.
        // Legacy hosts may use the default source identity with independently named frames.
        if (SceneSource?.Identity is { } active && active.SourceSessionId != CanvasFrameIdentity.Default().SourceSessionId
            && (frame.Identity.SourceSessionId != active.SourceSessionId || !frame.Identity.CanReplace(active)))
        {
            return;
        }

        if (_lastPublishedIdentity is { } previousIdentity && !frame.Identity.CanReplace(previousIdentity))
        {
            return;
        }

        var hadFrameShell = _frameShell is not null;
        EnsureFrameShell();
        AnnotationPreparation? annotations;
        if (FrameLayersPublishing is not null) _pendingTooltips = [];
        try
        {
            // The callback is a preparation step. It must not mutate host
            // visuals that the control cannot clean up after a failure.
            FrameLayersPublishing?.Invoke(this, frame);
            annotations = PrepareAnnotationLayer(frame);
        }
        catch
        {
            RestoreTooltipChanges();
            if (!hadFrameShell)
            {
                DetachFrameShell();
            }

            throw;
        }
        finally { _pendingTooltips = null; }

        _lastPublishedIdentity = frame.Identity;
        _hitTestFrame = frame;
        ClearRegisteredItemVisuals();
        _frameShell!.Width = frame.Width;
        _frameShell.Height = frame.Height;
        _regionViewport = frame.Viewport;
        UpdateSelectionOutline();
        ShowRegion(_regionPreview ?? SelectedRegion);
        UpdateAnnotationLayer(frame, annotations);
        if (_frameImage is not null)
        {
            _frameImage.Visibility = _rasterVisible ? Visibility.Visible : Visibility.Collapsed;
            _frameImage.Source = frame.Raster;
        }

        ViewModel.ApplyFrame(frame.Viewport, frame.VisibleItemCount, frame.TotalItemCount, frame.Items);
        if (ViewModel.Camera.GetViewportBounds(frame.Width, frame.Height) == frame.Viewport)
        {
            _anchorPanAwaitingFrame = false;
            _pointerPanAwaitingFrame = false;
            _scrollbarAwaitingFrame = false;
            if (_pendingPointerPanX != 0 || _pendingPointerPanY != 0)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(ApplyPendingPointerPan));
            if (IsAnchorPanning && (_pendingAnchorPanX != 0 || _pendingAnchorPanY != 0))
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(ApplyPendingAnchorPan));
            if (_pendingScrollbarPosition is not null)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(ApplyPendingScrollbarPan));
        }
        SetOverlayVisibility(Visibility.Visible);
        FramePublished?.Invoke(this, frame);
    }

    /// <summary>
    /// Attaches the persistent frame shell to the Viewbox exactly once. The
    /// shell holds the raster Image plus host-composed overlay canvases. It
    /// is never replaced per frame (ICW-317 no-flash invariant).
    /// </summary>
    private void EnsureFrameShell()
    {
        if (_frameShell is not null)
        {
            return;
        }

        var shell = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top
        };
        var image = new Image
        {
            Stretch = Stretch.Fill,
            SnapsToDevicePixels = true
        };
        var annotationLayer = new Canvas
        {
            ClipToBounds = true
        };
        shell.Children.Add(image);
        shell.Children.Add(_backgroundOverlayHost);
        shell.Children.Add(annotationLayer);
        shell.Children.Add(_foregroundOverlayHost);
        FramePresenter.Child = shell;

        _frameShell = shell;
        _frameImage = image;
        _annotationLayer = annotationLayer;
    }

    /// <summary>Detaches the frame shell, for example on host shutdown.</summary>
    public void DetachFrameShell()
    {
        ClearRegisteredItemVisuals();
        _tooltipCache.Clear();
        ClearAnnotationLayer();
        _frameShell?.Children.Remove(_backgroundOverlayHost);
        _frameShell?.Children.Remove(_foregroundOverlayHost);
        FramePresenter.Child = null;
        _frameShell = null;
        _hitTestFrame = null;
        _frameImage = null;
        _annotationLayer = null;
    }

    public void ResetCamera()
    {
        StopWheelPan();
        ViewModel.ResetCamera();
        ApplyViewportState();
    }

    public void SetSceneBounds(SpatialBounds bounds)
    {
        StopWheelPan();
        ViewModel.SetSceneBounds(bounds);
        ApplyViewportState();
    }

    /// <summary>Navigate to a world region using this control's actual display size.
    /// Returns true when the camera changes. Host-initiated navigation preserves the live-follow setting.</summary>
    public bool ShowWorldRegion(SpatialBounds region, bool preserveAspectRatio = true)
    {
        var size = GetViewportSize();
        var camera = ViewModel.Camera;
        var before = camera.Capture();
        if (!ViewModel.HasScene || !camera.FitRegion(region, size.Width, size.Height, preserveAspectRatio))
            return false;

        camera.ClampToBounds(ViewModel.SceneBounds, size.Width, size.Height);
        if (camera.Capture() == before) return false;
        StopWheelPan();
        SetViewportSize(size.Width, size.Height);
        ViewportChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Match a world Y interval while keeping this view's crossweb camera independent.</summary>
    public bool ShowVerticalRange(double start, double length)
    {
        if (!double.IsFinite(start) || !double.IsFinite(length) || length <= 0 || !double.IsFinite(start + length))
            return false;
        var size = GetViewportSize();
        var current = ViewModel.Camera.GetViewportBounds(size.Width, size.Height);
        if (current.Y == start && current.Height == length) return false;
        return ShowWorldRegion(new SpatialBounds(current.X, start, current.Width, length), preserveAspectRatio: false);
    }

    public static readonly DependencyProperty ReadoutVisibilityProperty = DependencyProperty.Register(
        nameof(ReadoutVisibility), typeof(Visibility), typeof(CanvasControl), new PropertyMetadata(Visibility.Visible));

    /// <summary>Visibility of the coordinate and pixel readout, independently configurable for each pane.</summary>
    public Visibility ReadoutVisibility
    {
        get => (Visibility)GetValue(ReadoutVisibilityProperty);
        set => SetValue(ReadoutVisibilityProperty, value);
    }

    public void RefreshScrollbars()
    {
        UpdateViewportScrollbars();
    }

    /// <summary>
    /// Releases every interaction resource the control owns when it leaves the
    /// visual tree (ICW-316A): the anchor-pan timer, mouse capture, override
    /// cursor, pointer state, and any scrollbar drag. A host can detach and
    /// re-attach the control without a stuck timer or captured mouse.
    /// </summary>
    private void OnControlUnloaded(object? sender, RoutedEventArgs e)
    {
        StopWheelPan();
        CancelPointerGesture();
        _followLiveIdleTimer.Stop();
    }

    private void OnGestureCaptureLost(object sender, MouseEventArgs e)
    {
        if (ReferenceEquals(sender, e.OriginalSource) && !ReferenceEquals(sender, Mouse.Captured))
        {
            var scrollbarWasScrubbing = _scrollbarDragAxis is not null;
            if (IsAnchorPanning)
            {
                _pendingAnchorPanX = 0;
                _pendingAnchorPanY = 0;
            }
            CancelPointerGesture(
                preservePendingAnchorFrame: _anchorPanAwaitingFrame,
                preservePendingPointerPan: _pointerPanAwaitingFrame || _pendingPointerPanX != 0 || _pendingPointerPanY != 0,
                preserveScrollbarFrame: _scrollbarAwaitingFrame || _pendingScrollbarPosition is not null);
            if (scrollbarWasScrubbing && !_scrollbarAwaitingFrame)
                ApplyPendingScrollbarPan();
        }
    }

    private void OnViewportMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopWheelPan();
        if (_anchorPanOrigin is not null)
        {
            return;
        }

        Focus();
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            if (BeginRegionDrag(e.GetPosition(RegionLayer), Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
            {
                NotifyManualNavigation();
                if (!ViewportHost.CaptureMouse()) CancelPointerGesture();
            }
            e.Handled = true;
            return;
        }

        if (!ViewportHost.CaptureMouse()) return;
        _pointerDownPosition = e.GetPosition(ViewportHost);
        _lastPointerPosition = _pointerDownPosition;
        _pointerMovedDuringDrag = false;
        SetGestureCursor(Cursors.SizeAll);
    }

    private void OnViewportMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_anchorPanOrigin is not null)
        {
            return;
        }

        if (_regionStart is not null)
        {
            EndRegionDrag(e.GetPosition(RegionLayer));
            CancelPointerGesture();
            e.Handled = true;
            return;
        }

        if (_lastPointerPosition is null) return;
        var pointerPosition = e.GetPosition(ViewportHost);
        var select = !_pointerMovedDuringDrag && !PointerExceededDragThreshold(pointerPosition);
        CancelPointerGesture(preservePendingPointerPan: _pointerPanAwaitingFrame || _pendingPointerPanX != 0 || _pendingPointerPanY != 0);
        if (select) SelectAtViewportPoint(pointerPosition);
    }

    private void OnViewportMouseMove(object sender, MouseEventArgs e)
    {
        var current = e.GetPosition(ViewportHost);
        if (_regionStart is not null)
        {
            NotifyManualNavigation();
            UpdateRegionDrag(e.GetPosition(RegionLayer));
            e.Handled = true;
            return;
        }
        PointerMoved?.Invoke(this, e);
        if (_anchorPanOrigin is not null)
        {
            _anchorPanPointer = current;
        }

        if (e.LeftButton == MouseButtonState.Pressed) UpdatePointerPan(current);
    }

    internal void UpdatePointerPan(Point current)
    {
        if (_lastPointerPosition is not Point previous) return;

        _lastPointerPosition = current;
        _pointerMovedDuringDrag |= PointerExceededDragThreshold(current);
        var deltaX = current.X - previous.X;
        var deltaY = current.Y - previous.Y;
        if (deltaX != 0 || deltaY != 0)
        {
            NotifyManualNavigation();
        }
        _pendingPointerPanX += deltaX;
        _pendingPointerPanY += deltaY;
        ApplyPendingPointerPan();
    }

    private void ApplyPendingPointerPan()
    {
        if (_pointerPanAwaitingFrame || (_pendingPointerPanX == 0 && _pendingPointerPanY == 0)) return;
        var width = Math.Max(1, ViewportHost.ActualWidth);
        var height = Math.Max(1, ViewportHost.ActualHeight);
        var deltaX = Math.Clamp(_pendingPointerPanX, -width * _maxAnchorPanStepFraction, width * _maxAnchorPanStepFraction);
        var deltaY = Math.Clamp(_pendingPointerPanY, -height * _maxAnchorPanStepFraction, height * _maxAnchorPanStepFraction);
        var before = ViewModel.Camera.Capture();
        ViewModel.Pan(deltaX, deltaY, width, height);
        var after = ViewModel.Camera.Capture();
        var appliedX = after.OffsetX - before.OffsetX;
        var appliedY = after.OffsetY - before.OffsetY;
        _pendingPointerPanX = appliedX == 0 ? 0 : _pendingPointerPanX - appliedX;
        _pendingPointerPanY = appliedY == 0 ? 0 : _pendingPointerPanY - appliedY;
        if (appliedX == 0 && appliedY == 0) return;
        _pointerPanAwaitingFrame = true;
        UpdateViewportScrollbars();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SelectAtViewportPoint(Point viewportPoint)
    {
        if (SceneSource is null
            || !double.IsFinite(viewportPoint.X)
            || !double.IsFinite(viewportPoint.Y)
            || !double.IsFinite(ViewModel.Camera.ScaleX)
            || !double.IsFinite(ViewModel.Camera.ScaleY)
            || ViewModel.Camera.ScaleX == 0
            || ViewModel.Camera.ScaleY == 0)
        {
            return;
        }

        if (_hitTestFrame is { } frame && FramePresenter.ActualWidth > 0 && FramePresenter.ActualHeight > 0 &&
            frame.Viewport.Width > 0 && frame.Viewport.Height > 0)
        {
            var position = ViewportHost.TranslatePoint(viewportPoint, FramePresenter);
            NotifyManualNavigation();
            SetSelection(HitTestFrame(frame, position));
            return;
        }

        var camera = ViewModel.Camera.Capture();
        var worldX = (viewportPoint.X - camera.OffsetX) / camera.ScaleX;
        var worldY = (viewportPoint.Y - camera.OffsetY) / camera.ScaleY;
        var selected = SceneSource.QueryPoint(worldX, worldY)
            .FirstOrDefault(item => CanvasItemHitTesting.Contains(item, worldX, worldY));
        NotifyManualNavigation();
        SetSelection(selected);
    }

    /// <summary>Select a host item, or clear selection with null. The camera is unchanged.</summary>
    public void SetSelection(ICanvasItem? selected)
    {
        if (ReferenceEquals(SelectedItem, selected))
        {
            return;
        }

        SelectedItem = selected;
        UpdateSelectionOutline();
        SelectionChanged?.Invoke(this, new CanvasSelectionChangedEventArgs(selected));
    }

    private void OnViewportMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopWheelPan();
        CancelPointerGesture();
        if (!ViewportHost.CaptureMouse()) return;
        _anchorPanOrigin = e.GetPosition(ViewportHost);
        _anchorPanPointer = _anchorPanOrigin.Value;
        SetGestureCursor(Cursors.ScrollAll);
        ShowPanAnchor(_anchorPanOrigin.Value);
        _anchorPanTimer.Start();
        e.Handled = true;
    }

    /// <summary>Whether the viewport is currently scrolling from a held right-button anchor.</summary>
    public bool IsAnchorPanning => _anchorPanOrigin.HasValue;

    /// <summary>Whether pan must retain the displayed raster until a complete replacement arrives.</summary>
    public bool RequiresCompleteFrame => IsAnchorPanning || _anchorPanAwaitingFrame ||
        _pointerPanAwaitingFrame || _scrollbarAwaitingFrame;

    private void OnViewportMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_anchorPanOrigin is null)
        {
            return;
        }

        _pendingAnchorPanX = 0;
        _pendingAnchorPanY = 0;
        var waitForCompleteFrame = _anchorPanAwaitingFrame;
        CancelPointerGesture(preservePendingAnchorFrame: waitForCompleteFrame);
        e.Handled = true;
    }

    private void OnAnchorPanTick(object? sender, EventArgs e)
    {
        if (_anchorPanOrigin is not Point anchor)
        {
            return;
        }

        var deltaX = ApplyDeadZone((_anchorPanPointer.X - anchor.X) * _panScale, _panDeadZone);
        var deltaY = ApplyDeadZone((_anchorPanPointer.Y - anchor.Y) * _panScale, _panDeadZone);
        if (deltaX == 0 && deltaY == 0)
        {
            return;
        }

        _pendingAnchorPanX -= deltaX * _panGain;
        _pendingAnchorPanY -= deltaY * _panGain;
        var size = GetViewportSize();
        _pendingAnchorPanX = Math.Clamp(_pendingAnchorPanX, -size.Width * 2, size.Width * 2);
        _pendingAnchorPanY = Math.Clamp(_pendingAnchorPanY, -size.Height * 2, size.Height * 2);
        ApplyPendingAnchorPan();
    }

    private void ApplyPendingAnchorPan()
    {
        if (_anchorPanAwaitingFrame || (_pendingAnchorPanX == 0 && _pendingAnchorPanY == 0))
            return;

        var width = Math.Max(1, ViewportHost.ActualWidth);
        var height = Math.Max(1, ViewportHost.ActualHeight);
        var maxStepX = width * _maxAnchorPanStepFraction;
        var maxStepY = height * _maxAnchorPanStepFraction;
        var deltaX = Math.Clamp(_pendingAnchorPanX, -maxStepX, maxStepX);
        var deltaY = Math.Clamp(_pendingAnchorPanY, -maxStepY, maxStepY);
        var before = ViewModel.Camera.Capture();
        ViewModel.Pan(deltaX, deltaY, width, height);
        var after = ViewModel.Camera.Capture();
        var appliedX = after.OffsetX - before.OffsetX;
        var appliedY = after.OffsetY - before.OffsetY;
        _pendingAnchorPanX = appliedX == 0 ? 0 : _pendingAnchorPanX - appliedX;
        _pendingAnchorPanY = appliedY == 0 ? 0 : _pendingAnchorPanY - appliedY;
        if (appliedX == 0 && appliedY == 0) return;
        _anchorPanAwaitingFrame = true;
        NotifyManualNavigation();
        UpdateViewportScrollbars();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    // Sign-preserving exponential curve (ICW-311). The dead-zone guard keeps
    // the magnitude positive, so the fractional exponent never sees a negative
    // base and cannot produce NaN.
    private static double ApplyDeadZone(double value, double deadZone)
    {
        var magnitude = Math.Abs(value);
        if (magnitude <= deadZone)
        {
            return 0;
        }

        return Math.Sign(value) * Math.Pow(magnitude - deadZone, _panExponent);
    }

    private void ShowPanAnchor(Point anchor)
    {
        Canvas.SetLeft(PanAnchorVisual, anchor.X - (PanAnchorVisual.Width / 2));
        Canvas.SetTop(PanAnchorVisual, anchor.Y - (PanAnchorVisual.Height / 2));
        PanAnchorVisual.Visibility = Visibility.Visible;
    }

    private bool PointerExceededDragThreshold(Point current) =>
        Math.Abs(current.X - _pointerDownPosition.X) > 2 || Math.Abs(current.Y - _pointerDownPosition.Y) > 2;

    private void SetGestureCursor(Cursor cursor)
    {
        _previousCursor = Mouse.OverrideCursor;
        _gestureCursor = cursor;
        Mouse.OverrideCursor = cursor;
    }

    private void CancelPointerGesture(bool preservePendingAnchorFrame = false,
        bool preservePendingPointerPan = false, bool preserveScrollbarFrame = false)
    {
        _anchorPanTimer.Stop();
        _anchorPanOrigin = null;
        _anchorPanAwaitingFrame = preservePendingAnchorFrame;
        if (!preservePendingAnchorFrame)
        {
            _pendingAnchorPanX = 0;
            _pendingAnchorPanY = 0;
        }
        _pointerPanAwaitingFrame = preservePendingPointerPan;
        if (!preservePendingPointerPan)
        {
            _pendingPointerPanX = 0;
            _pendingPointerPanY = 0;
        }
        if (!preserveScrollbarFrame) _scrollbarAwaitingFrame = false;
        if (!preserveScrollbarFrame)
        {
            _pendingScrollbarAxis = null;
            _pendingScrollbarPosition = null;
        }
        _lastPointerPosition = null;
        _pointerMovedDuringDrag = false;
        _scrollbarDragAxis = null;
        _scrollbarDragPointerOffset = 0;
        PanAnchorVisual.Visibility = Visibility.Collapsed;
        CancelRegionDrag();
        if (_gestureCursor is not null && ReferenceEquals(Mouse.OverrideCursor, _gestureCursor))
            Mouse.OverrideCursor = _previousCursor;
        _gestureCursor = null;
        _previousCursor = null;

        if (Mouse.Captured is UIElement captured &&
            (captured == ViewportHost || captured == HorizontalScrollbarThumb || captured == VerticalScrollbarThumb))
            captured.ReleaseMouseCapture();
    }

    private void OnScrollbarTrackMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopWheelPan();
        if (sender is not Border track || e.OriginalSource is Border { Name: "HorizontalScrollbarThumb" or "VerticalScrollbarThumb" })
        {
            return;
        }

        var axis = track == HorizontalScrollbarTrack ? ViewportScrollbarAxis.Horizontal : ViewportScrollbarAxis.Vertical;
        var thumb = axis == ViewportScrollbarAxis.Horizontal ? HorizontalScrollbarThumb : VerticalScrollbarThumb;
        var pointer = e.GetPosition(ViewportScrollbarOverlay);
        var trackLength = axis == ViewportScrollbarAxis.Horizontal ? track.ActualWidth : track.ActualHeight;
        var thumbLength = axis == ViewportScrollbarAxis.Horizontal ? thumb.ActualWidth : thumb.ActualHeight;
        var pointerPosition = axis == ViewportScrollbarAxis.Horizontal ? pointer.X : pointer.Y;
        var trackPosition = axis == ViewportScrollbarAxis.Horizontal ? Canvas.GetLeft(track) : Canvas.GetTop(track);
        PanToScrollbarPosition(axis, (pointerPosition - trackPosition - (thumbLength / 2)) / Math.Max(1, trackLength - thumbLength));
        e.Handled = true;
    }

    private void OnScrollbarThumbMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        StopWheelPan();
        if (sender is not Border thumb)
        {
            return;
        }

        if (!thumb.CaptureMouse()) return;
        _scrollbarDragAxis = thumb == HorizontalScrollbarThumb ? ViewportScrollbarAxis.Horizontal : ViewportScrollbarAxis.Vertical;
        var pointer = e.GetPosition(thumb);
        _scrollbarDragPointerOffset = _scrollbarDragAxis == ViewportScrollbarAxis.Horizontal ? pointer.X : pointer.Y;
        e.Handled = true;
    }

    private void OnScrollbarThumbMouseMove(object sender, MouseEventArgs e)
    {
        if (_scrollbarDragAxis is not ViewportScrollbarAxis axis || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var track = axis == ViewportScrollbarAxis.Horizontal ? HorizontalScrollbarTrack : VerticalScrollbarTrack;
        var thumb = axis == ViewportScrollbarAxis.Horizontal ? HorizontalScrollbarThumb : VerticalScrollbarThumb;
        var pointer = e.GetPosition(track);
        var pointerPosition = axis == ViewportScrollbarAxis.Horizontal ? pointer.X : pointer.Y;
        var trackLength = axis == ViewportScrollbarAxis.Horizontal ? track.ActualWidth : track.ActualHeight;
        var thumbLength = axis == ViewportScrollbarAxis.Horizontal ? thumb.ActualWidth : thumb.ActualHeight;
        PanToScrollbarPosition(axis, (pointerPosition - _scrollbarDragPointerOffset) / Math.Max(1, trackLength - thumbLength));
        e.Handled = true;
    }

    private void OnScrollbarThumbMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_scrollbarDragAxis is not null)
        {
            var frameIsPending = _scrollbarAwaitingFrame;
            CancelPointerGesture(preserveScrollbarFrame: frameIsPending || _pendingScrollbarPosition is not null);
            if (!frameIsPending) ApplyPendingScrollbarPan();
        }
        e.Handled = true;
    }

    private void PanToScrollbarPosition(ViewportScrollbarAxis axis, double targetPosition)
    {
        _pendingScrollbarAxis = axis;
        _pendingScrollbarPosition = Math.Clamp(targetPosition, 0, 1);
        NotifyManualNavigation();
        ApplyPendingScrollbarPan();
    }

    private void ApplyPendingScrollbarPan()
    {
        if (_scrollbarAwaitingFrame || _pendingScrollbarAxis is not ViewportScrollbarAxis axis ||
            _pendingScrollbarPosition is not double targetPosition) return;

        var before = ViewModel.Camera.Capture();
        var delta = ViewportScrollbarPolicy.ComputePanDelta(
            before,
            ViewModel.SceneBounds,
            Math.Max(1, ViewportHost.ActualWidth),
            Math.Max(1, ViewportHost.ActualHeight),
            axis,
            targetPosition);
        if (delta == 0)
        {
            _pendingScrollbarAxis = null;
            _pendingScrollbarPosition = null;
            return;
        }

        ViewModel.Pan(axis == ViewportScrollbarAxis.Horizontal ? delta : 0,
            axis == ViewportScrollbarAxis.Vertical ? delta : 0,
            Math.Max(1, ViewportHost.ActualWidth),
            Math.Max(1, ViewportHost.ActualHeight));
        if (ViewModel.Camera.Capture() == before)
        {
            _pendingScrollbarAxis = null;
            _pendingScrollbarPosition = null;
            return;
        }

        _pendingScrollbarAxis = null;
        _pendingScrollbarPosition = null;
        _scrollbarAwaitingFrame = true;
        UpdateViewportScrollbars();
        ViewportChanged?.Invoke(this, EventArgs.Empty);
    }

    private void UpdateViewportScrollbars()
    {
        var width = Math.Max(1, ViewportHost.ActualWidth);
        var height = Math.Max(1, ViewportHost.ActualHeight);
        UpdateScrollbar(ViewportScrollbarAxis.Horizontal, ViewportScrollbarPolicy.ComputeMetrics(ViewModel.Camera.Capture(), ViewModel.SceneBounds, width, height, ViewportScrollbarAxis.Horizontal), HorizontalScrollbarTrack, HorizontalScrollbarThumb, 10, height - 20, Math.Max(0, width - 24), 24);
        UpdateScrollbar(ViewportScrollbarAxis.Vertical, ViewportScrollbarPolicy.ComputeMetrics(ViewModel.Camera.Capture(), ViewModel.SceneBounds, width, height, ViewportScrollbarAxis.Vertical), VerticalScrollbarTrack, VerticalScrollbarThumb, width - 20, 10, Math.Max(0, height - 24), 24);
    }

    private static void UpdateScrollbar(ViewportScrollbarAxis axis, ViewportScrollbarMetrics metrics, Border track, Border thumb, double left, double top, double trackLength, double minimumThumbLength)
    {
        if (!metrics.IsScrollable || trackLength <= minimumThumbLength)
        {
            track.Visibility = Visibility.Collapsed;
            thumb.Visibility = Visibility.Collapsed;
            return;
        }

        track.Visibility = Visibility.Visible;
        thumb.Visibility = Visibility.Visible;
        var thumbLength = Math.Clamp(trackLength * metrics.ViewportFraction, minimumThumbLength, trackLength);
        var thumbPosition = (trackLength - thumbLength) * metrics.PositionFraction;
        Canvas.SetLeft(track, left);
        Canvas.SetTop(track, top);
        Canvas.SetLeft(thumb, axis == ViewportScrollbarAxis.Horizontal ? left + thumbPosition : left);
        Canvas.SetTop(thumb, axis == ViewportScrollbarAxis.Vertical ? top + thumbPosition : top);
        if (axis == ViewportScrollbarAxis.Horizontal)
        {
            track.Width = trackLength;
            thumb.Width = thumbLength;
        }
        else
        {
            track.Height = trackLength;
            thumb.Height = thumbLength;
        }
    }

    private void OnViewportMouseLeave(object sender, MouseEventArgs e)
    {
        PixelometerWorldText.Text = "WORLD X --  Y --";
        PixelometerTileText.Text = "TILE --";
        PixelometerValueText.Text = "PIXEL --";
    }

    private void OnViewportMouseWheel(object sender, MouseWheelEventArgs e)
    {
        var origin = e.GetPosition(ViewportHost);
        var width = Math.Max(1, Math.Ceiling(ViewportHost.ActualWidth));
        var height = Math.Max(1, Math.Ceiling(ViewportHost.ActualHeight));

        if (ViewModel.HasScene && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            if (e.Delta != 0)
            {
                NotifyManualNavigation();
            }
            var lines = SystemParameters.WheelScrollLines;
            var distance = lines < 0 ? height : lines * 16.0;
            _pendingWheelPan += e.Delta / 120.0 * distance;
            if (_lastWheelFrame == 0 && _pendingWheelPan != 0)
            {
                _lastWheelFrame = System.Diagnostics.Stopwatch.GetTimestamp();
                CompositionTarget.Rendering += OnWheelPanFrame;
            }
        }
        else if (ViewModel.HasScene)
        {
            StopWheelPan();
            var requestedScaleDelta = Math.Pow(_mouseWheelZoomDelta, e.Delta / 120.0);
            var (minimumScaleX, minimumScaleY) = ViewModel.ComputeMinimumZoom(width, height);
            var zoomDeltas = ViewportZoomPolicy.ComputeWheelDeltas(
                ViewModel.Camera.ScaleX,
                ViewModel.Camera.ScaleY,
                minimumScaleX,
                minimumScaleY,
                requestedScaleDelta);
            if (zoomDeltas.HasChange
                && ViewModel.Camera.Zoom(zoomDeltas.ScaleX, zoomDeltas.ScaleY, new ScreenPoint(origin.X, origin.Y)))
            {
                NotifyManualNavigation();
                ViewModel.ApplyZoomFloor(width, height);
                ViewModel.ApplyViewportSize(width, height);
                UpdateViewportScrollbars();
                ViewportChanged?.Invoke(this, EventArgs.Empty);
            }
        }

        // Let the host observe the wheel position (for the pixelometer).
        PointerWheel?.Invoke(this, e);
        e.Handled = true;
    }

    private void OnWheelPanFrame(object? sender, EventArgs e)
    {
        var now = System.Diagnostics.Stopwatch.GetTimestamp();
        var elapsed = System.Diagnostics.Stopwatch.GetElapsedTime(_lastWheelFrame, now);
        _lastWheelFrame = now;
        var delta = Math.Abs(_pendingWheelPan) < 0.5
            ? _pendingWheelPan
            : _pendingWheelPan * (1 - Math.Exp(-elapsed.TotalSeconds / 0.045));
        _pendingWheelPan -= delta;
        var previous = ViewModel.Camera.Capture().OffsetY;
        ViewModel.Pan(0, delta, ViewportHost.ActualWidth, ViewportHost.ActualHeight);
        var moved = ViewModel.Camera.Capture().OffsetY != previous;
        if (moved)
        {
            NotifyManualNavigation();
            UpdateViewportScrollbars();
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        }

        if (_pendingWheelPan == 0 || !moved)
        {
            StopWheelPan();
        }
    }

    private void StopWheelPan()
    {
        CompositionTarget.Rendering -= OnWheelPanFrame;
        _lastWheelFrame = 0;
        _pendingWheelPan = 0;
    }

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        ApplyViewportState();
    }

    private void ApplyViewportState()
    {
        SetViewportSize(ViewportHost.ActualWidth, ViewportHost.ActualHeight);
    }
}
