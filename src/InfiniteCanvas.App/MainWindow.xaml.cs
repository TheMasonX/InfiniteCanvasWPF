using System.Diagnostics;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;
using InfiniteCanvas.Spatial;
using InfiniteCanvas.ViewModels;
using Serilog;

namespace InfiniteCanvas.App;

public partial class MainWindow : Window, ICanvasSceneSource
{
    private LiveSpatialIndexService<SampleAnnotation> _spatialIndex = null!;
    private CameraTransform _camera = null!;
    private readonly CoalescingAsyncAction _renderAction;
    private readonly DispatcherTimer _resizeTimer;
    private readonly SampleAnnotationLabelProviderSet _sampleProviderSet = new();
    private MainViewModel _mainViewModel = new();
    private readonly CancellationTokenSource _lifetime = new();
    private readonly SemaphoreSlim _generationGate = new(1, 1);
    private readonly bool _canSaveSettings;
    private readonly string _settingsPath = System.IO.Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "InfiniteCanvas",
        "settings.json");
    private readonly string _sourceSessionId = Guid.NewGuid().ToString("N");
    private List<SampleImageTile> _tiles = [];
    private readonly DispatcherTimer _liveTimer = new(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(200) };
    private readonly Stopwatch _materialClock = new();
    private readonly Queue<SampleAnnotation> _arrivingDefects = new();
    private double _pendingRows;
    private double _rowsPerSecond = 0.25;
    private GeneratorOptions? _liveOptions;
    private int _unindexedDefects;
    private System.Collections.Concurrent.ConcurrentDictionary<string, SpatialBounds> _tileBoundsById = new();
    private SpatialBounds _sceneBounds;
    private readonly Dictionary<CanvasControl, ViewportInterestRegistry.View> _paneInterest = new();
    private readonly Dictionary<CanvasControl, ZeroCopyBitmapFactory> _paneBuffers = new();
    private readonly ViewportInterestRegistry _interestRegistry;
    private CanvasControl? _selectionOwner;
    private bool _changingSelection;
    private readonly Dictionary<CanvasControl, PaneTileRevision> _paneTileRevisions = new();
    private sealed class PaneTileRevision { public long Value; }
    private readonly Dictionary<CanvasControl, PaneFrameState> _publishedPanes = new();
    private readonly record struct PaneFrameState(CameraSnapshot Camera, int Width, int Height,
        CanvasFrameIdentity Content, long ResidentVersion);
    private readonly DemoMaterialReports _materialReports = new();
    private readonly Dictionary<CanvasControl, (SlitOverlay Slits, WebEdgeOverlay Edges)> _mapOverlays = [];

    private readonly Canvas _tileGridOverlay = new() { IsHitTestVisible = false };
    private CameraSnapshot _lastPublishedCamera;
    private IReadOnlyList<SampleImageTile> _lastPublishedVisibleTiles = [];
    private CameraSnapshot? _lastGridCamera;
    private string[]? _lastGridTileIds;
    private Point? _hoverPointerPosition;
    private AnnotationDisplayOptions _annotationDisplayOptions = AnnotationDisplayOptions.Default;
    private int _tileColumns = 2;
    private int _tileRows = 32;
    private int _tilePixelWidth = CanvasUserSettings.DefaultTilePixelWidth;
    private int _tilePixelHeight = CanvasUserSettings.DefaultTilePixelHeight;
    private int _objectsPerTile = 16;
    private double _minimumSparseTilePixelSize = CanvasUserSettings.DefaultMinimumSparseTilePixelSize;
    private int _generationSeed = 1729;
    private int _busyOperationCount;
    private readonly SampleImageTileSource _backgroundTileSource = new();
    private readonly BackgroundTileMaterializer _backgroundTileMaterializer;
    private bool _showBackgroundImages = true;
    private bool _showImageTiles = true;
    private bool _showSparseImageTiles = true;
    private bool _showTileGrid = true;
    private bool _interpolateMinifiedNativePixels = true;
    private IReadOnlyList<FeatureDisplayItem> _selectedAnnotationFeatures = [];
    private TileWorkCoordinator _tileCoordinator = null!;
    private readonly RenderRequestTracker _renderRequestTracker = new();
    private int _diagnosticsFrameCount;
    private readonly Stopwatch _diagnosticsStopwatch = Stopwatch.StartNew();
    private long _lastFrameTicks;
    private long _totalFrameTicks;
    private int _frameCount;
    private int _tileRefreshQueued;
    private int _shutdownStarted;
    private long _lastDiagnosticsExportTicks;
    private string? _lastCacheSummaryLog;
    private int _lastCacheSummaryVisibleCount = -1;
    private long _sceneRevision;
    private long _backgroundLayerRevision;
    private long _defectLayerRevision;
    private long _tileGridLayerRevision;
    private long _annotationLayerRevision;
    private long _pixelometerRevision;
    private long _displayRevision;
    private long _selectionRevision;

    public IReadOnlyList<FeatureDisplayItem> SelectedAnnotationFeatures => _selectedAnnotationFeatures;

    public MainWindow()
    {
        InitializeComponent();
        AttachMapOverlays(CanvasSurface);
        FillOffwebCheckBox.Click += (_, _) => UpdateEdgeAppearance();
        ShowMissingCheckBox.Click += (_, _) => UpdateEdgeAppearance();

        _camera = CanvasSurface.ViewModel.Camera;
        CanvasSurface.ViewportChanged += OnCanvasViewportChanged;
        CanvasSurface.PointerMoved += OnCanvasPointerMoved;
        CanvasSurface.PointerWheel += OnCanvasPointerMoved;
        CanvasSurface.SelectionChanged += OnCanvasSelectionChanged;
        CanvasSurface.SizeChanged += OnViewportSizeChanged;
        // The canvas owns the frame shell and raster display (ICW-315). The
        // host keeps overlay composition and populates it per published frame.
        CanvasSurface.FramePublished += OnCanvasFramePublished;
        CanvasSurface.ProviderSet = _sampleProviderSet;
        // The window is the concrete data-source implementation behind the
        // canvas boundary (ICW-312, ADR-0007). The control consumes content
        // only through this contract, never through app types. The scene
        // source is the single item-query authority (ICW-316A F-001).
        CanvasSurface.SceneSource = this;

        // The MainViewModel is stable for the window lifetime. Regeneration
        // reuses it so user-edited settings never reset to defaults.
        DataContext = _mainViewModel;
        InitializeSpatialState();
        _tileCoordinator = new TileWorkCoordinator();
        _backgroundTileMaterializer = new BackgroundTileMaterializer(
            _backgroundTileSource,
            _tileCoordinator,
            TileCacheBudget.DefaultMaxBytes);
        _interestRegistry = new ViewportInterestRegistry(_tileCoordinator, _backgroundTileMaterializer);
        _paneInterest.Add(CanvasSurface, _interestRegistry.Register());
        RegisterPane(DefectViewport);
        AddSelector(PrimaryMapHost, CanvasSurface, 0);
        UpdateViewCount();
        DefectViewport.FramePublished += (_, _) => DefectViewport.RasterVisible = true;
        _renderAction = new CoalescingAsyncAction(DispatchRenderFrameAsync, OnRenderActionFaulted);

        _resizeTimer = new DispatcherTimer(TimeSpan.FromMilliseconds(150), DispatcherPriority.Background, OnResizeElapsed, Dispatcher)
        {
            IsEnabled = false
        };

        CanvasSurface.SetPixelometerReadout("WORLD X --  Y --", "TILE --", "PIXEL --");
        ApplySettingsToUi(CanvasUserSettingsStore.LoadForEditing(_settingsPath, out _canSaveSettings));
        if (!_canSaveSettings)
        {
            Title += " (settings recovery)";
            Log.Warning("Opening with default settings and preserving unreadable file {Path}", _settingsPath);
        }

        Loaded += OnLoaded;
        _liveTimer.Tick += (_, _) => SafeAsyncEventHandler.Handle(AppendLiveRowAsync, ex =>
        {
            LiveModeCheckBox.IsChecked = false;
            StatusText.Text = ex.Message;
        }, "append live inspection row");
        Closed += OnClosed;
    }

    private void InitializeSpatialState()
    {
        _spatialIndex = new LiveSpatialIndexService<SampleAnnotation>(new StrTreeSpatialIndexBuilder<SampleAnnotation>());
    }

    // --- ICanvasSceneSource (ICW-312, ICW-316A, ADR-0007) ---
    // The window implements the canvas data-source contract. The canvas
    // consumes content only through these members, never through concrete
    // application types. The scene source is the single item-query authority
    // (F-001); the duplicate ICanvasSpatialQuerySource is removed.

    public SpatialBounds SceneBounds => _sceneBounds;

    public CanvasFrameIdentity Identity => CaptureFrameIdentity(0);

    public int TotalItemCount => _spatialIndex.Count;

    public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;

    public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds viewport)
    {
        // IReadOnlyList<out T> is covariant, so the SampleAnnotation result
        // converts directly to IReadOnlyList<ICanvasItem>.
        return _spatialIndex.Query(viewport);
    }

    // Named point-query contract (ICW-316A F-001). Consumers never construct
    // a magic probe box; the epsilon probe is contained in this one method.
    public IReadOnlyList<ICanvasItem> QueryPoint(double worldX, double worldY)
    {
        const double probeSize = 0.01;
        return _spatialIndex.Query(new SpatialBounds(worldX, worldY, probeSize, probeSize));
    }

    public bool TryReadResidentPixel(double worldX, double worldY, int mipLevel, out CanvasPixelSample sample)
        => TryReadPixel(this, _tiles, worldX, worldY, mipLevel, out sample);

    private bool TryReadPixel(ICanvasSceneSource source, IReadOnlyList<SampleImageTile> tiles, double worldX, double worldY, int mipLevel, out CanvasPixelSample sample)
    {
        // Non-blocking resident read: never initiates tile generation
        // (ICW-P0-PIXELOMETER-READOUT, closed by ICW-312). Tile geometry is
        // derived from the scene bounds and grid counts, never from a
        // representative first tile (ICW-316A F-001).
        if (tiles.Count == 0 || _liveOptions is not { } layout)
        {
            sample = default;
            return false;
        }

        var tileWidth = _sceneBounds.Width / _tileColumns;
        var tileHeight = layout.PixelHeight;
        if (!TileGridIndexLookup.TryGetTileIndex(
                worldX,
                worldY,
                _sceneBounds,
                tileWidth,
                tileHeight,
                _tileColumns,
                tiles.Count,
                out var tileIndex))
        {
            sample = default;
            return false;
        }

        var tile = tiles[tileIndex];

        byte background;
        var readoutRequest = tile.CreateBackgroundTileRequest(mipLevel);
        int readoutMipLevel;
        int readoutWidth;
        int readoutHeight;
        if (_backgroundTileMaterializer.TryGetBestResident(readoutRequest, out var payload))
        {
            readoutMipLevel = payload.Request.MipLevel;
            readoutWidth = payload.Width;
            readoutHeight = payload.Height;
            var sourceX = Math.Clamp((int)((worldX - tile.Bounds.X) * readoutWidth / tile.Bounds.Width), 0, Math.Max(0, readoutWidth - 1));
            var sourceY = Math.Clamp((int)((worldY - tile.Bounds.Y) * readoutHeight / tile.Bounds.Height), 0, Math.Max(0, readoutHeight - 1));
            background = payload.Pixels[(sourceY * readoutWidth) + sourceX];
        }
        else
        {
            background = tile.PlaceholderValue;
            readoutMipLevel = mipLevel;
            var dimensions = BackgroundTileMipPolicy.GetDimensions(tile.PixelWidth, tile.PixelHeight, mipLevel);
            readoutWidth = dimensions.Width;
            readoutHeight = dimensions.Height;
        }

        var annotations = source.QueryPoint(worldX, worldY).OfType<SampleAnnotation>();
        var defect = DefectOverlaySampler.SampleDefect(annotations, worldX, worldY);
        var tileInfo = new BackgroundTileReadoutInfo(tile.Id, readoutMipLevel, readoutWidth, readoutHeight);
        sample = new CanvasPixelSample(background, defect.GetValueOrDefault(), tile.Id, tileInfo.Format())
        {
            DisplayValue = defect ?? background
        };
        return true;
    }

    private void OnCanvasViewportChanged(object? sender, EventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnCanvasViewportChangedAsync, ReportAsyncEventFailure, "viewport refresh");
    }

    private async Task OnCanvasViewportChangedAsync()
    {
        if (!IsLoaded || _lifetime.IsCancellationRequested)
        {
            return;
        }

        await RequestRenderAsync();
    }

    private void OnCanvasPointerMoved(object? sender, MouseEventArgs e)
    {
        _hoverPointerPosition = CanvasSurface.GetViewportPointer(e);
        UpdatePixelometer(_hoverPointerPosition.Value);
    }

    private void OnAboutButtonClicked(object sender, RoutedEventArgs e)
    {
        new AboutDialog { Owner = this }.ShowDialog();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnLoadedAsync, ReportAsyncEventFailure, "window initialization");
    }

    private async Task OnLoadedAsync()
    {
        Loaded -= OnLoaded;
        try
        {
            ApplyGenerationControlsToUi();
            ApplyDisplayOptionsFromUi();
            await RegenerateSceneAsync(fitToWidth: true);
            if (!_lifetime.IsCancellationRequested) RestoreMaps();
        }
        catch (OperationCanceledException ex)
        {
            Log.Debug(ex, "OnLoaded canceled");
        }
        catch (Exception exception)
        {
            CanvasSurface.SetLoadingState("INITIALIZATION FAILED", visible: true);
            StatusText.Text = exception.Message;
        }
    }

    private void ApplyGenerationControlsToUi()
    {
        TilesXSliderTextBox.Value = _tileColumns;
        TilesYSliderTextBox.Value = _tileRows;
        TilePixelWidthSliderTextBox.Value = _tilePixelWidth;
        TilePixelHeightSliderTextBox.Value = _tilePixelHeight;
        ObjectsPerTileSliderTextBox.Value = _objectsPerTile;
        MinimumSparseTilePixelSizeSliderTextBox.Value = _minimumSparseTilePixelSize;
        GenerationSeedSliderTextBox.Value = _generationSeed;
    }

    private void ApplySettingsToUi(CanvasUserSettings settings)
    {
        SlitCount.Value = settings.Simulation.SlitCount;
        LeftEdge.Value = 100 * settings.Simulation.LeftEdgeFraction;
        RightEdge.Value = 100 * settings.Simulation.RightEdgeFraction;
        EdgeWander.Value = 100 * settings.Simulation.EdgeWanderFraction;
        ShowSlitsCheckBox.IsChecked = settings.ShowSlits;
        ShowWebEdgesCheckBox.IsChecked = settings.ShowWebEdges;
        FillOffwebCheckBox.IsChecked = settings.FillOffweb;
        ShowMissingCheckBox.IsChecked = settings.MarkMissingEdges;
        UpdateEdgeAppearance();
        LoadViewConfiguration(settings);
        LiveModeCheckBox.IsChecked = settings.LiveMode;
        LiveInterval.Value = settings.LiveIntervalMilliseconds;
        MaterialSpeed.Value = settings.MaterialSpeedRowsPerSecond;
        CanvasSurface.SetFollowLiveEnd(settings.FollowLiveEnd);
        FollowLiveIdleResumeCheckBox.IsChecked = settings.FollowLiveIdleResumeEnabled;
        FollowLiveIdleDelaySeconds.Value = settings.FollowLiveIdleResumeDelaySeconds;
        _tileColumns = settings.TileColumns;
        _tileRows = settings.TileRows;
        _tilePixelWidth = settings.TilePixelWidth;
        _tilePixelHeight = settings.TilePixelHeight;
        _objectsPerTile = settings.ObjectsPerTile;
        _minimumSparseTilePixelSize = settings.MinimumSparseTilePixelSize;
        _generationSeed = settings.GenerationSeed;
        ApplyGenerationControlsToUi();
        DisplayModeComboBox.SelectedIndex = settings.AnnotationDisplayMode;
        OutlineThicknessSlider.Value = settings.OutlineThickness;
        LabelSizeSlider.Value = settings.LabelSize;
        MaximumLabelSeveritySliderTextBox.Value = settings.MaximumLabelSeverity;
        LabelDisplayComboBox.SelectedIndex = settings.LabelDisplay;
        ShowLabelsCheckBox.IsChecked = settings.ShowLabels;
        ShowBoxesCheckBox.IsChecked = settings.ShowBoxes;
        ShowTileGridCheckBox.IsChecked = settings.ShowTileGrid;
        _showTileGrid = settings.ShowTileGrid;
        ShowImageTilesCheckBox.IsChecked = settings.ShowImageTiles;
        _showImageTiles = settings.ShowImageTiles;
        ShowSparseImageTilesCheckBox.IsChecked = settings.ShowSparseImageTiles;
        _showSparseImageTiles = settings.ShowSparseImageTiles;
        ShowBackgroundImagesCheckBox.IsChecked = settings.ShowBackgroundImages;
        _showBackgroundImages = settings.ShowBackgroundImages;
        _mainViewModel.ApplySettings(settings);
        // The canvas owns the raster Image element; the host drives its
        // visibility from the layer-visibility settings (ICW-315).
        UpdateRasterVisibility();
    }

    private async Task RegenerateSceneAsync(bool fitToWidth)
    {
        await _generationGate.WaitAsync(_lifetime.Token);
        BeginBusyOperation();
        RegenerateButton.IsEnabled = false;
        var previousSummary = SceneSummaryText.Text;
        var committed = false;
        try
        {
            CanvasSurface.SetLoadingState("GENERATING TILE MATERIAL", visible: true);
            var tileCount = checked(_tileColumns * _tileRows);
            StatusText.Text = $"Generating metadata for {tileCount:N0} inspection tiles";
            SceneSummaryText.Text = $"{tileCount:N0} TILE INSPECTION SCENE ({_tileColumns} x {_tileRows})";

            // The noise settings view model is stable for the window lifetime,
            // so the generator reads the same snapshot that remains bound to UI.
            var backgroundSettings = _mainViewModel.CreateBackgroundSettingsSnapshot();
            var options = new GeneratorOptions(
                    ImageCount: tileCount,
                    PixelWidth: _tilePixelWidth,
                    PixelHeight: _tilePixelHeight,
                    ObjectsPerTile: _objectsPerTile,
                    Columns: _tileColumns,
                    Rows: _tileRows,
                    Seed: _generationSeed,
                    DefectPoolSize: 64,
                    TargetValue: backgroundSettings.TargetValue,
                    Noise: backgroundSettings.Noise,
                    CircleCount: backgroundSettings.CircleCount,
                    NoiseScale: backgroundSettings.NoiseScale,
                    NoiseOctaves: backgroundSettings.NoiseOctaves,
                    NoiseLacunarity: backgroundSettings.NoiseLacunarity,
                    NoiseGain: backgroundSettings.NoiseGain,
                    NoiseAmplitude: backgroundSettings.NoiseAmplitude,
                    ShowTileLabels: backgroundSettings.ShowTileLabels);
            var replacement = (await Task.Run(() => SampleImageGenerator.GenerateSet(options), _lifetime.Token)).ToList();
            LiveSpatialIndexService<SampleAnnotation> replacementIndex;
            SpatialBounds replacementBounds;
            try
            {
                replacementBounds = GetSceneBounds(replacement);
                replacementIndex = new(new StrTreeSpatialIndexBuilder<SampleAnnotation>());
                replacementIndex.AddRange(replacement.SelectMany(tile => tile.Annotations));
                await replacementIndex.PublishSnapshotAsync(_lifetime.Token);
                _lifetime.Token.ThrowIfCancellationRequested();
            }
            catch
            {
                SampleImageTile.DisposeDefectTemplatePools(replacement);
                throw;
            }
            var retiredTiles = _tiles;
            foreach (var pane in _paneInterest.Keys.ToArray()) pane.ClearFrame();
            ClearDetail();

            CanvasSurface.ResetCamera();
            _sceneRevision++;
            _backgroundLayerRevision++;
            _defectLayerRevision++;
            _tileGridLayerRevision++;
            _annotationLayerRevision++;
            _pixelometerRevision++;
            _backgroundTileMaterializer.AdvanceScene();

            // Dispose defect template pools from the previous scene. The pool is
            // shared across all tiles in a generation set, so we collect unique
            // references and dispose them once at the scene boundary.
            // Cancel any in-flight tile generation from the previous scene.
            _tileCoordinator.CancelAll();

            committed = true;
            _tiles = replacement;
            _spatialIndex = replacementIndex;
            foreach (var feed in _otherViews.Values) feed.Reset();
            _liveOptions = options;
            _arrivingDefects.Clear();
            _pendingRows = 0;
            _materialClock.Reset();
            if (_liveTimer.IsEnabled) _materialClock.Start();
            _unindexedDefects = 0;
            _backgroundTileSource.SetTiles(_tiles);

            // Cache tile bounds by id for center-distance scheduling (ICW-205).
            // The map is rebuilt once per scene, not per frame.
            var tileBoundsById = new System.Collections.Concurrent.ConcurrentDictionary<string, SpatialBounds>(StringComparer.Ordinal);
            for (var i = 0; i < _tiles.Count; i++)
            {
                tileBoundsById[_tiles[i].Id] = _tiles[i].Bounds;
            }

            _tileBoundsById = tileBoundsById;

            _sceneBounds = replacementBounds;
            _materialReports.Reset(_sceneBounds, options, ReadReportSettings());
            CanvasSurface.SetSceneBounds(_sceneBounds);

            StatusText.Text = $"Publishing {_spatialIndex.Count:N0} classified annotations";
            SampleImageTile.DisposeDefectTemplatePools(retiredTiles);

            if (fitToWidth)
            {
                FitSceneToWidth();
            }
            else
            {
                ClampCameraToScene();
            }

            CanvasSurface.SetLoadingState(null, visible: false);
            await RequestRenderAsync();
            // Notify scene-source consumers that the scene content changed
            // (ICW-312). The canvas and any external host re-query through
            // the source contract.
            SceneChanged?.Invoke(this, new CanvasSceneChangedEventArgs(Identity));
            foreach (var feed in _otherViews.Values) feed.NotifyChanged();
        }
        catch
        {
            if (!committed)
            {
                SceneSummaryText.Text = previousSummary;
                if (_liveOptions is { } previous)
                {
                    _tileColumns = previous.Columns;
                    _tileRows = previous.Rows ?? previous.ImageCount / previous.Columns;
                    _tilePixelWidth = previous.PixelWidth;
                    _tilePixelHeight = previous.PixelHeight;
                    _objectsPerTile = previous.ObjectsPerTile;
                    _generationSeed = previous.Seed;
                    ApplyGenerationControlsToUi();
                }
            }
            StatusText.Text = "Scene regeneration failed";
            throw;
        }
        finally
        {
            CanvasSurface.SetLoadingState(null, visible: false);
            RegenerateButton.IsEnabled = true;
            EndBusyOperation();
            _generationGate.Release();
        }
    }

    private void OnLiveIntervalChanged(object sender, RoutedPropertyChangedEventArgs<double> e) =>
        _liveTimer.Interval = TimeSpan.FromMilliseconds(e.NewValue);

    private void OnLiveSettingsInteraction(object sender, RoutedEventArgs e) =>
        CanvasSurface.NotifyFollowLiveControlInteraction();

    private void OnBackgroundTileMaterialized(PaneTileRevision revision)
    {
        Interlocked.Increment(ref revision.Value);
        if (_lifetime.IsCancellationRequested || Interlocked.Exchange(ref _tileRefreshQueued, 1) != 0)
        {
            return;
        }

        _ = Dispatcher.InvokeAsync(async () =>
        {
            Interlocked.Exchange(ref _tileRefreshQueued, 0);
            if (IsLoaded && !_lifetime.IsCancellationRequested)
            {
                await RequestRenderAsync();
            }
        }, DispatcherPriority.Background);
    }

    private async Task RetryBackgroundTileAsync(CanvasControl pane, BackgroundTileCacheKey key,
        ViewportInterestRegistry.View interest, Guid cacheId, Exception error)
    {
        if (error is OperationCanceledException || _backgroundTileMaterializer.GetRetryDelay(key) is not { } delay)
            return;

        await Task.Delay(delay + TimeSpan.FromMilliseconds(1), _lifetime.Token).ConfigureAwait(false);
        await Dispatcher.InvokeAsync(() =>
        {
            if (_lifetime.IsCancellationRequested || !pane.IsVisible ||
                !_paneInterest.TryGetValue(pane, out var current) || current != interest ||
                !interest.Contains(key) ||
                cacheId != _backgroundTileMaterializer.ActiveCacheId) return;
            _publishedPanes.Remove(pane);
            SafeAsyncEventHandler.Handle(RequestRenderAsync, ReportAsyncEventFailure, "background tile retry");
        }, DispatcherPriority.Background);
    }

    private async Task RequestRenderAsync()
    {
        BeginBusyOperation();
        try
        {
            await _renderAction.RequestAsync();
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException) when (_lifetime.IsCancellationRequested)
        {
        }
        finally
        {
            EndBusyOperation();
        }
    }

    private Task DispatchRenderFrameAsync(CancellationToken cancellationToken)
    {
        if (Dispatcher.CheckAccess())
        {
            return RenderPanesAsync(cancellationToken);
        }

        return Dispatcher.InvokeAsync(() => RenderPanesAsync(cancellationToken)).Task.Unwrap();
    }

    private static void OnRenderActionFaulted(Exception exception)
    {
        Serilog.Log.Error(exception, "Render action failed");
    }

    private SampleImageTile[] GetVisibleTiles(SpatialBounds viewport, IReadOnlyList<SampleImageTile> tiles)
    {
        if (tiles.Count == 0 || _liveOptions is not { } layout) return [];
        var rows = tiles.Count / layout.Columns;
        // Include a touching row at an exact boundary to match SpatialBounds.Intersects.
        var first = (int)Math.Clamp(Math.Ceiling((viewport.Y - _sceneBounds.Y) / layout.PixelHeight) - 1, 0, rows);
        var end = (int)Math.Clamp(Math.Floor((viewport.Bottom - _sceneBounds.Y) / layout.PixelHeight) + 1, first, rows);
        var visible = new List<SampleImageTile>();
        for (var index = first * layout.Columns; index < end * layout.Columns; index++)
        {
            var tile = tiles[index];
            if (tile.Bounds.Intersects(viewport)) visible.Add(tile);
        }
        return visible.ToArray();
    }

    private async Task RenderPanesAsync(CancellationToken token)
    {
        // The render queue owns buffers. Retire a removed pane after its worker has returned.
        foreach (var removed in _paneBuffers.Keys.Where(p => !_paneInterest.ContainsKey(p)).ToArray())
        {
            _paneBuffers[removed].Dispose();
            _paneBuffers.Remove(removed);
        }
        foreach (var pane in _paneInterest.Keys.ToArray())
        {
            token.ThrowIfCancellationRequested();
            if (_paneInterest.ContainsKey(pane) && pane.IsVisible)
            {
                try { await RenderFrameAsync(pane, token); }
                catch (OperationCanceledException) when (token.IsCancellationRequested) { throw; }
                catch (Exception exception)
                {
                    Log.Error(exception, "Viewport render failed for source {Source}", pane.SceneSource?.Identity.SourceSessionId);
                    pane.SetLoadingState("VIEWPORT RENDER FAILED", true);
                }
            }
        }
    }

    private async Task RenderFrameAsync(CanvasControl pane, CancellationToken cancellationToken)
    {
        var viewportSize = pane.GetViewportSize();
        if (!IsLoaded || viewportSize.Width < 1 || viewportSize.Height < 1)
        {
            return;
        }

        var width = Math.Clamp((int)Math.Ceiling(viewportSize.Width), 1, 4096);
        var height = Math.Clamp((int)Math.Ceiling(viewportSize.Height), 1, 4096);
        if (pane.ViewModel.SceneBounds != _sceneBounds) pane.SetSceneBounds(_sceneBounds);
        pane.ViewModel.ApplyZoomFloor(width, height);
        pane.ViewModel.Camera.ClampToBounds(_sceneBounds, width, height);
        var camera = pane.ViewModel.Camera.Capture();
        var viewport = camera.GetViewportBounds(width, height);
        var source = pane.SceneSource ?? this;
        var feed = source as GeneratedView;
        if (feed != null) await feed.EnsureRowsAsync(cancellationToken);
        if (!ReferenceEquals(source, pane.SceneSource) || !_paneInterest.ContainsKey(pane)) return;
        if (!_paneTileRevisions.TryGetValue(pane, out var tileRevision))
            _paneTileRevisions.Add(pane, tileRevision = new PaneTileRevision());
        var state = new PaneFrameState(camera, width, height, source.Identity, Interlocked.Read(ref tileRevision.Value));
        if (_publishedPanes.TryGetValue(pane, out var previous) && state == previous) return;
        var stopwatch = Stopwatch.StartNew();
        var requestVersion = _renderRequestTracker.BeginRequest();
        var frameIdentity = CaptureFrameIdentity(requestVersion, feed?.SessionId);
        var selectedAtRequest = pane.SelectedItem;
        var interpolateMinifiedNativePixels = _interpolateMinifiedNativePixels;

        // Compute the viewport interest set for tile work culling (ICW-143)
        // and center-distance scheduling (ICW-205). Visible tiles are those
        // intersecting the current viewport. Prefetch is empty for now â€” a
        // configurable margin can be added later.
        var mipLevel = BackgroundTileMipPolicy.SelectMipLevel(camera);
        var centerX = viewport.X + (viewport.Width / 2.0);
        var centerY = viewport.Y + (viewport.Height / 2.0);
        var visibleTiles = GetVisibleTiles(viewport, feed?.Tiles ?? _tiles);
        var rasterTiles = visibleTiles.Where(tile =>
        {
            var start = camera.WorldToScreen(tile.Bounds.X, tile.Bounds.Y);
            var end = camera.WorldToScreen(tile.Bounds.Right, tile.Bounds.Bottom);
            return Math.Max(0, Math.Ceiling(start.X - 0.5)) < Math.Min(width, Math.Ceiling(end.X - 0.5))
                && Math.Max(0, Math.Ceiling(start.Y - 0.5)) < Math.Min(height, Math.Ceiling(end.Y - 0.5));
        }).ToArray();
        var visibleTileKeys = _showBackgroundImages
            ? rasterTiles
                .Select(tile => tile.CreateBackgroundTileRequest(mipLevel).CacheKey)
                .ToHashSet()
            : new HashSet<BackgroundTileCacheKey>();

        // Squared distance from the camera center to each tile center, so the
        // coordinator drains closest visible tiles first. Returns 0 for keys
        // with no known bounds (stale revisions) to keep ordering stable.
        Func<BackgroundTileCacheKey, double>? squaredDistanceFromCenter = key =>
        {
            if (!_tileBoundsById.TryGetValue(key.TileId, out var bounds))
            {
                return 0d;
            }

            var dx = (bounds.X + (bounds.Width / 2.0)) - centerX;
            var dy = (bounds.Y + (bounds.Height / 2.0)) - centerY;
            return (dx * dx) + (dy * dy);
        };

        // Publish the interest set to the coordinator. This cancels any
        // queued generation for tiles outside the viewport and orders the
        // remaining queue by visibility, center distance, and mip suitability.
        var interest = _paneInterest[pane];
        _paneInterest[pane].Publish(new ViewportInterestSet(
            visibleTileKeys,
            new HashSet<BackgroundTileCacheKey>(),
            centerX,
            centerY,
            mipLevel,
            squaredDistanceFromCenter));

        if (_showBackgroundImages)
        {
            var cacheId = _backgroundTileMaterializer.ActiveCacheId;
            foreach (var tile in rasterTiles)
            {
                var request = tile.CreateBackgroundTileRequest(mipLevel);
                if (_backgroundTileMaterializer.TryGetResident(request, out _)
                    || !tile.ShouldGenerateForPixelSize(camera, _minimumSparseTilePixelSize))
                {
                    continue;
                }

                _backgroundTileMaterializer.Request(
                    request,
                    interest,
                    _lifetime.Token,
                    onCompleted: _ => OnBackgroundTileMaterialized(tileRevision),
                    onFailed: error => SafeAsyncEventHandler.Handle(
                        () => RetryBackgroundTileAsync(pane, request.CacheKey, interest, cacheId, error),
                        ReportAsyncEventFailure, "background tile retry"));
            }
        }

        if (!_paneBuffers.TryGetValue(pane, out var factory) || factory.Width != width || factory.Height != height)
        {
            factory?.Dispose();
            _paneBuffers[pane] = factory = new ZeroCopyBitmapFactory(width, height);
        }

        var frame = await Task.Run(() =>
        {
            var visibleItems = feed?.Index.Query(viewport) ?? _spatialIndex.Query(viewport);
            var residentCandidates = new List<BackgroundTilePayload>(rasterTiles.Length);
            foreach (var tile in rasterTiles)
            {
                var request = tile.CreateBackgroundTileRequest(mipLevel);
                if (_backgroundTileMaterializer.TryGetBestResident(request, out var payload))
                {
                    residentCandidates.Add(payload);
                }
            }

            var residentPayloads = residentCandidates
                .ToDictionary(payload => payload.Request.CacheKey);

            var bitmap = factory.GenerateFrozenBitmap(
                rasterTiles,
                visibleItems,
                camera,
                residentPayloads,
                minimumSparseTilePixelSize: _minimumSparseTilePixelSize,
                showImageTiles: _showImageTiles,
                showBackgroundImages: _showBackgroundImages,
                showSparseImageTiles: _showSparseImageTiles,
                showAnnotationBoxes: _annotationDisplayOptions.ShowBoxes,
                annotationBoxRenderMode: _annotationDisplayOptions.Mode,
                annotationOutlineThickness: _annotationDisplayOptions.OutlineThickness,
                interpolateMinifiedNativePixels: interpolateMinifiedNativePixels);
            // The worker can redraw its scratch section as soon as this copy completes.
            // WPF owns the pixels it presents, including while the UI thread is busy.
            var snapshot = new WriteableBitmap(bitmap);
            snapshot.Freeze();
            return (Bitmap: snapshot, VisibleItems: visibleItems, VisibleTiles: visibleTiles, ResidentPayloads: residentPayloads);
        }, cancellationToken);

        // If a newer render request has started since we began, discard
        // this stale frame to prevent out-of-order publication.
        if (!_renderRequestTracker.IsCurrent(requestVersion))
            return;

        if (!ReferenceEquals(source, pane.SceneSource) || !_paneInterest.ContainsKey(pane) || !pane.IsVisible) return;
        // Input can change while the serialized worker is running.
        var currentSize = pane.GetViewportSize();
        if (pane.ViewModel.Camera.Capture() != camera || currentSize != viewportSize || source.Identity != state.Content)
            return;
        if (pane != CanvasSurface)
        {
            if (pane == DefectViewport && !ReferenceEquals(pane.SelectedItem, selectedAtRequest)) return;
            pane.PublishFrame(new CanvasFrame(frame.Bitmap, frame.VisibleItems, viewport, source.TotalItemCount, frameIdentity));
            _publishedPanes[pane] = state;
            pane.SetLoadingState(null, false);
            _renderRequestTracker.Advance();
            return;
        }
        PublishFrame(frame.Bitmap, frame.VisibleItems, frame.VisibleTiles, camera, frameIdentity);
        _publishedPanes[pane] = state;
        _renderRequestTracker.Advance();

        stopwatch.Stop();
        var generatedTileCount = _backgroundTileMaterializer.ResidentCount;
        var visibleBackgroundTileCount = frame.ResidentPayloads.Count;
        UpdateCacheStatus(visibleBackgroundTileCount);
        var coordinatorCounters = _tileCoordinator.GetCounters();
        var queuedTileCount = coordinatorCounters.QueuedCount;
        var completedTiles = visibleTiles.Where(tile => tile.GenerationDuration.HasValue).ToArray();
        var averageGenerationMilliseconds = completedTiles.Length == 0
            ? 0
            : completedTiles.Average(tile => tile.GenerationDuration!.Value.TotalMilliseconds);
        // Update loading indicator: show the busy bar when tile generation
        // is actively running or queued (ICW-319 method surface).
        var hasPendingTileWork = coordinatorCounters.PendingCount > 0;
        CanvasSurface.SetBusyIndicatorVisible(hasPendingTileWork);

        StatusText.Text = $"Frame {width}x{height}  |  {stopwatch.Elapsed.TotalMilliseconds:F1} ms  |  " +
            $"Zoom {camera.ScaleX:F3}x  |  " +
            $"Backgrounds {visibleBackgroundTileCount}/{frame.VisibleTiles.Length} visible, {generatedTileCount} total  |  " +
            $"Queue {queuedTileCount}  |  Gen {averageGenerationMilliseconds:F1} ms  |  " +
            $"Coord {{A{coordinatorCounters.ActiveCount} Q{coordinatorCounters.QueuedCount} " +
            $"C{coordinatorCounters.CompletedCount} X{coordinatorCounters.CanceledCount} " +
            $"F{coordinatorCounters.FailedCount}}}";
        UpdateZoomDisplay(camera, width, height);
        // Accumulate frame timing for periodic diagnostics logging.
        var frameElapsed = stopwatch.Elapsed;
        _lastFrameTicks = frameElapsed.Ticks;
        _totalFrameTicks += frameElapsed.Ticks;
        _frameCount++;
        _diagnosticsFrameCount++;

        // Log diagnostics every 120 frames (~2 seconds at 60 fps).
        if (_diagnosticsFrameCount >= 120 && _diagnosticsStopwatch.Elapsed.TotalSeconds >= 1.0)
        {
            var avgMs = _totalFrameTicks / (double)_frameCount / TimeSpan.TicksPerMillisecond;
            var totalTiles = _tiles.Count;
            var fetchedTiles = _backgroundTileMaterializer.ResidentCount;
            var cacheDiagnostics = _backgroundTileMaterializer.GetDiagnosticsSnapshot(queuedTileCount);
            var generatedMs = averageGenerationMilliseconds;

            Serilog.Log.Information(
                "FrameDiag: {FrameCount,6}f | avg {AvgMs,7:F1}ms | " +
                "coord {CoordActive,3}a/{CoordQueued,3}q/{CoordCompleted,6}c/{CoordCanceled,4}x/{CoordFailed,3}f | " +
                "tiles {FetchedTiles,4}/{TotalTiles,4} fetched | " +
                "avgGen {AvgGenMs,6:F1}ms | " +
                "cache {CacheUsedBytes,10:N0}/{CacheMaxBytes,10:N0}b " +
                "resident {CacheResidentVariants,4} inFlight {CacheInFlight,4} " +
                "reject {CacheAdmissionRejections,4} evict {CacheEvictions,4} " +
                "stale {CacheStaleCompletions,4} cancel {CacheCancellations,4}",
                _frameCount, avgMs,
                coordinatorCounters.ActiveCount, coordinatorCounters.QueuedCount,
                coordinatorCounters.CompletedCount, coordinatorCounters.CanceledCount,
                coordinatorCounters.FailedCount,
                fetchedTiles, totalTiles, generatedMs,
                cacheDiagnostics.UsedBytes, cacheDiagnostics.MaxBytes,
                cacheDiagnostics.ResidentVariants.Count, cacheDiagnostics.InFlightCount,
                cacheDiagnostics.AdmissionRejectionCount, cacheDiagnostics.EvictionCount,
                cacheDiagnostics.StaleCompletionCount, cacheDiagnostics.CancellationCount);

            _diagnosticsFrameCount = 0;
            _diagnosticsStopwatch.Restart();
        }

        if (CanvasSurface.IsMouseOver && _hoverPointerPosition is Point hoverPointer)
        {
            UpdatePixelometer(hoverPointer);
        }
    }

    private void PublishFrame(
        BitmapSource bitmap,
        IReadOnlyList<SampleAnnotation> annotations,
        IReadOnlyList<SampleImageTile> visibleTiles,
        CameraSnapshot camera,
        CanvasFrameIdentity identity)
    {
        _lastPublishedCamera = camera;
        _lastPublishedVisibleTiles = visibleTiles;
        var frame = new CanvasFrame(
            raster: bitmap,
            items: annotations,
            viewport: camera.GetViewportBounds(bitmap.PixelWidth, bitmap.PixelHeight),
            totalItemCount: CanvasSurface.SceneSource?.TotalItemCount ?? 0,
            identity: identity,
            layerPlan: CreateLayerPlan(identity));
        CanvasSurface.PublishFrame(frame);
    }

    private void OnCanvasFramePublished(object? sender, CanvasFrame frame)
    {

        UpdateTileGridLayer(_lastPublishedCamera, _lastPublishedVisibleTiles, frame.Width, frame.Height);
    }

    private CanvasFrameIdentity CaptureFrameIdentity(long renderSequence, string? sessionId = null)
    {
        return new CanvasFrameIdentity(
            sessionId ?? _sourceSessionId,
            _sceneRevision,
            new CanvasLayerRevisionVector(
                _backgroundLayerRevision,
                _defectLayerRevision,
                _tileGridLayerRevision,
                _annotationLayerRevision,
                _pixelometerRevision),
            _displayRevision,
            _selectionRevision,
            renderSequence);
    }

    private CanvasLayerPlan CreateLayerPlan(CanvasFrameIdentity identity)
    {
        return new CanvasLayerPlan(
        [
            new(CanvasLayerKind.Raster, true, identity.RenderSequence),
            new(CanvasLayerKind.BackgroundMaterial, _showBackgroundImages, identity.LayerRevisions.Background),
            new(CanvasLayerKind.DefectImagery, _showSparseImageTiles, identity.LayerRevisions.Defect),
            new(CanvasLayerKind.TileGrid, _showTileGrid, identity.LayerRevisions.TileGrid),
            new(CanvasLayerKind.Annotations, true, identity.LayerRevisions.Annotations),
            new(CanvasLayerKind.Labels, _annotationDisplayOptions.ShowLabels, identity.LayerRevisions.Annotations),
            new(CanvasLayerKind.Selection, CanvasSurface.SelectedItem is not null, identity.SelectionRevision),
            new(CanvasLayerKind.Pixelometer, true, identity.LayerRevisions.Pixelometer)
        ]);
    }

    private void UpdateTileGridLayer(CameraSnapshot camera, IReadOnlyList<SampleImageTile> visibleTiles, int frameWidth, int frameHeight)
    {
        var gridLayer = _tileGridOverlay;
        if (!_showTileGrid)
        {
            gridLayer.Children.Clear();
            _lastGridCamera = null;
            _lastGridTileIds = null;
            return;
        }

        // ICW-326: the grid is built from the camera-visible tile set, not the
        // whole scene. Per-frame cost now scales with the visible tiles in the
        // publish hot path instead of the total scene size.
        var tileIds = new string[visibleTiles.Count];
        for (var i = 0; i < visibleTiles.Count; i++)
        {
            tileIds[i] = visibleTiles[i].Id;
        }

        // Skip the rebuild when neither the camera nor the visible tile set
        // changed since the last publish (for example a tile-completion
        // re-render at an unchanged camera).
        if (_lastGridCamera == camera
            && _lastGridTileIds is not null
            && _lastGridTileIds.AsSpan().SequenceEqual(tileIds))
        {
            return;
        }

        _lastGridCamera = camera;
        _lastGridTileIds = tileIds;

        gridLayer.Children.Clear();
        var gridBrush = new SolidColorBrush(Color.FromArgb(180, 40, 210, 190));
        gridBrush.Freeze();

        var sceneY = _sceneBounds.Y;
        var sceneX = _sceneBounds.X;
        foreach (var worldX in visibleTiles.SelectMany(tile => new[] { tile.Bounds.X, tile.Bounds.Right }).Distinct())
        {
            var screenX = camera.WorldToScreen(worldX, sceneY).X;
            gridLayer.Children.Add(new Line
            {
                X1 = screenX,
                X2 = screenX,
                Y1 = 0,
                Y2 = frameHeight,
                Stroke = gridBrush,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });
        }

        foreach (var worldY in visibleTiles.SelectMany(tile => new[] { tile.Bounds.Y, tile.Bounds.Bottom }).Distinct())
        {
            var screenY = camera.WorldToScreen(sceneX, worldY).Y;
            gridLayer.Children.Add(new Line
            {
                X1 = 0,
                X2 = frameWidth,
                Y1 = screenY,
                Y2 = screenY,
                Stroke = gridBrush,
                StrokeThickness = 1,
                SnapsToDevicePixels = true
            });
        }
    }

    private void FitSceneToWidth()
    {
        ApplyFitToWidthZoom();
        ClampCameraToScene();
    }

    private static SpatialBounds GetSceneBounds(IReadOnlyList<SampleImageTile> tiles)
    {
        var left = tiles.Min(tile => tile.Bounds.X);
        var top = tiles.Min(tile => tile.Bounds.Y);
        var right = tiles.Max(tile => tile.Bounds.Right);
        var bottom = tiles.Max(tile => tile.Bounds.Bottom);
        return new SpatialBounds(left, top, right - left, bottom - top);
    }

    private void ClampCameraToScene()
    {
        var viewportSize = CanvasSurface.GetViewportSize();
        var width = Math.Clamp((int)Math.Ceiling(viewportSize.Width), 1, 4096);
        var height = Math.Clamp((int)Math.Ceiling(viewportSize.Height), 1, 4096);
        CanvasSurface.ViewModel.ApplyZoomFloor(width, height);
        _camera.ClampToBounds(_sceneBounds, width, height);
        CanvasSurface.RefreshScrollbars();
    }

    private void OnCanvasSelectionChanged(object? sender, CanvasSelectionChangedEventArgs e)
    {
        if (_changingSelection || sender is not CanvasControl map) return;
        if (e.SelectedItem is { } item)
        {
            _changingSelection = true;
            try
            {
                if (_selectionOwner != map) _selectionOwner?.SetSelection(null);
                _selectionOwner = map;
                DefectViewport.Visibility = Visibility.Visible;
                DefectPrompt.Visibility = Visibility.Collapsed;
                DefectViewport.RasterVisible = false;
                DefectViewport.SceneSource = map.SceneSource;
                DefectViewport.SetSceneBounds(_sceneBounds);
                DefectViewport.SetSelection(item);
                FocusDetail(item);
                DefectCaption.Text = item is SampleAnnotation mark ? $"{mark.Classification}  ·  {mark.Id}" : item.Id;
            }
            finally { _changingSelection = false; }
        }
        else if (_selectionOwner == map) ClearDetail();
        else return;
        SafeAsyncEventHandler.Handle(
            () => OnCanvasSelectionChangedAsync(e.SelectedItem),
            ReportAsyncEventFailure,
            "annotation selection");
    }

    private async Task OnCanvasSelectionChangedAsync(ICanvasItem? item)
    {
        _selectionRevision++;
        _annotationLayerRevision++;
        _selectedAnnotationFeatures = item is SampleAnnotation annotation ? annotation.GetFeatureDisplayItems() : [];
        FeatureDataGrid.ItemsSource = SelectedAnnotationFeatures;
        if (!CanvasSurface.IsLoadingVisible)
        {
            await RequestRenderAsync();
        }
    }

    private void OnShowBackgroundImagesChanged(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnShowBackgroundImagesChangedAsync(sender, e),
            ReportAsyncEventFailure,
            "background visibility update");
    }

    private async Task OnShowBackgroundImagesChangedAsync(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _showBackgroundImages = ShowBackgroundImagesCheckBox.IsChecked ?? true;
            _displayRevision++;
            _backgroundLayerRevision++;
        if (!_showBackgroundImages)
        {
            _tileCoordinator.CancelAll();
        }
        UpdateRasterVisibility();
        await RequestRenderAsync();
    }

    private void OnShowImageTilesChanged(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnShowImageTilesChangedAsync(sender, e),
            ReportAsyncEventFailure,
            "image visibility update");
    }

    private async Task OnShowImageTilesChangedAsync(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _showImageTiles = ShowImageTilesCheckBox.IsChecked ?? true;
            _displayRevision++;
            _annotationLayerRevision++;
        UpdateRasterVisibility();
        await RequestRenderAsync();
    }

    private void OnShowSparseImageTilesChanged(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnShowSparseImageTilesChangedAsync(sender, e),
            ReportAsyncEventFailure,
            "sparse image visibility update");
    }

    private async Task OnShowSparseImageTilesChangedAsync(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _showSparseImageTiles = ShowSparseImageTilesCheckBox.IsChecked ?? true;
            _displayRevision++;
            _defectLayerRevision++;
        UpdateRasterVisibility();
        await RequestRenderAsync();
    }

    private void UpdateZoomDisplay(CameraSnapshot camera, double viewportWidth, double viewportHeight)
    {
        var (minimumScaleX, minimumScaleY) = CanvasSurface.ViewModel.ComputeMinimumZoom(viewportWidth, viewportHeight);
        var percent = ViewportZoomPolicy.ComputeDisplayPercent(
            camera.ScaleX,
            camera.ScaleY,
            minimumScaleX,
            minimumScaleY);
        var uniformFit = Math.Max(minimumScaleX, minimumScaleY);
        ZoomPresetComboBox.Text = Math.Abs(camera.ScaleX - camera.ScaleY) <= uniformFit * 1e-8
            ? $"{percent:F0}%"
            : $"X {camera.ScaleX / uniformFit:P1}  Y {camera.ScaleY / uniformFit:P1}";
    }

    private void OnZoomPresetSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnZoomPresetSelectionChangedAsync(sender, e),
            ReportAsyncEventFailure,
            "zoom preset update");
    }

    private async Task OnZoomPresetSelectionChangedAsync(object sender, SelectionChangedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        var mode = ZoomPresetComboBox.SelectedIndex;
        if (mode < 0)
        {
            return;
        }

        ZoomPresetComboBox.SelectedIndex = -1;
        if (mode == 7)
        {
            CustomZoomPanel.Visibility = Visibility.Visible;
            CustomZoomTextBox.Focus();
            CustomZoomTextBox.SelectAll();
            return;
        }

        CustomZoomPanel.Visibility = Visibility.Collapsed;
        await ApplyZoomPresetAsync(mode);
    }

    private void OnCustomZoomClicked(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(ApplyCustomZoomAsync, ReportAsyncEventFailure, "custom zoom update");
    }

    private void OnCustomZoomKeyDown(object sender, KeyEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnCustomZoomKeyDownAsync(sender, e),
            ReportAsyncEventFailure,
            "custom zoom input");
    }

    private async Task OnCustomZoomKeyDownAsync(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            return;
        }

        e.Handled = true;
        await ApplyCustomZoomAsync();
    }

    private async Task ApplyCustomZoomAsync()
    {
        if (!double.TryParse(CustomZoomTextBox.Text, out var percent)
            || !double.IsFinite(percent)
            || percent <= 0)
        {
            StatusText.Text = "Custom zoom must be a positive percentage";
            CustomZoomTextBox.Focus();
            CustomZoomTextBox.SelectAll();
            return;
        }

        CanvasSurface.PauseFollowLiveEndForManualNavigation();
        ApplyPercentZoom(percent);
        ClampCameraToScene();
        await RequestRenderAsync();
    }

    private async Task ApplyZoomPresetAsync(int mode)
    {
        if (_tiles.Count == 0)
        {
            return;
        }

        CanvasSurface.PauseFollowLiveEndForManualNavigation();
        switch (mode)
        {
            case 0:
                ApplyFitToWidthZoom();
                break;
            case 1:
                ApplyFitToHeightZoom();
                break;
            case 2:
            case 3:
            case 4:
            case 5:
            case 6:
                var percent = mode switch
                {
                    2 => 50,
                    3 => 75,
                    4 => 100,
                    5 => 150,
                    _ => 200
                };
                ApplyPercentZoom(percent);
                break;
            default:
                return;
        }

        ClampCameraToScene();
        await RequestRenderAsync();
    }

    private void ApplyPercentZoom(double percent)
    {
        var viewportSize = CanvasSurface.GetViewportSize();
        var width = Math.Max(1, viewportSize.Width);
        var height = Math.Max(1, viewportSize.Height);
        var (minimumScaleX, minimumScaleY) = CanvasSurface.ViewModel.ComputeMinimumZoom(width, height);
        var baseUniformScale = Math.Max(minimumScaleX, minimumScaleY);
        var targetScale = baseUniformScale * (percent / 100.0);
        ApplyTargetZoom(targetScale, minimumScaleX, minimumScaleY, width, height);
    }

    private void ApplyFitToWidthZoom() => ApplyFitZoom(fitWidth: true);

    private void ApplyFitToHeightZoom() => ApplyFitZoom(fitWidth: false);

    private void ApplyFitZoom(bool fitWidth)
    {
        var viewport = CanvasSurface.GetViewportSize();
        var width = Math.Max(1, viewport.Width);
        var height = Math.Max(1, viewport.Height);
        var (floorX, floorY) = CanvasSurface.ViewModel.ComputeMinimumZoom(width, height);
        ApplyTargetZoom(fitWidth ? floorX : floorY, floorX, floorY, width, height);
    }

    private void ApplyTargetZoom(double target, double floorX, double floorY, double width, double height)
    {
        _camera.Zoom(Math.Max(target, floorX) / _camera.ScaleX,
            Math.Max(target, floorY) / _camera.ScaleY, new ScreenPoint(width / 2, height / 2));
    }

    private void OnViewportSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (!IsLoaded || CanvasSurface.IsLoadingVisible)
        {
            return;
        }

        _resizeTimer.Stop();
        _resizeTimer.Start();
    }

    private void OnResizeElapsed(object? sender, EventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnResizeElapsedAsync, ReportAsyncEventFailure, "resize refresh");
    }

    private async Task OnResizeElapsedAsync()
    {
        _resizeTimer.Stop();
        try
        {
            ClampCameraToScene();
            await RequestRenderAsync();
        }
        catch (OperationCanceledException)
        {
        }
    }

    private void OnAnnotationValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e) => RefreshAnnotationOptions();

    private void OnAnnotationChoiceChanged(object sender, SelectionChangedEventArgs e) => RefreshAnnotationOptions();

    private void OnAnnotationOptionsChanged(object sender, RoutedEventArgs e) => RefreshAnnotationOptions();

    private void RefreshAnnotationOptions()
    {
        if (IsLoaded)
        {
            SafeAsyncEventHandler.Handle(RefreshAnnotationOptionsAsync, ReportAsyncEventFailure, "annotation display update");
        }
    }

    private Task RefreshAnnotationOptionsAsync()
    {
        ApplyDisplayOptionsFromUi();
        return RequestRenderAsync();
    }

    private void OnShowTileGridChanged(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            () => OnShowTileGridChangedAsync(sender, e),
            ReportAsyncEventFailure,
            "tile-grid visibility update");
    }

    private async Task OnShowTileGridChangedAsync(object sender, RoutedEventArgs e)
    {
        if (!IsLoaded)
        {
            return;
        }

        _showTileGrid = ShowTileGridCheckBox.IsChecked ?? true;
        _displayRevision++;
        _tileGridLayerRevision++;
        await RequestRenderAsync();
    }

    private void OnMinifiedNativePixelInterpolationChanged(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            OnMinifiedNativePixelInterpolationChangedAsync,
            ReportAsyncEventFailure,
            "native-pixel interpolation update");
    }

    private async Task OnMinifiedNativePixelInterpolationChangedAsync()
    {
        if (!IsLoaded)
        {
            return;
        }

        _interpolateMinifiedNativePixels = MinifiedNativePixelInterpolationCheckBox.IsChecked == true;
        _displayRevision++;
        await RequestRenderAsync();
    }

    private void ApplyDisplayOptionsFromUi()
    {
        var selectedMode = DisplayModeComboBox.SelectedIndex switch
        {
            1 => AnnotationBoxRenderMode.Fill,
            2 => AnnotationBoxRenderMode.OutlineAndFill,
            _ => AnnotationBoxRenderMode.Outline
        };

        var nextOptions = new AnnotationDisplayOptions(
            selectedMode,
            Math.Round(OutlineThicknessSlider.Value, 2),
            Math.Round(LabelSizeSlider.Value, 2),
            (int)Math.Round(LabelLimitSlider.Value),
            (int)Math.Round(MaximumLabelSeveritySliderTextBox.Value),
            (AnnotationLabelDisplay)Math.Clamp(LabelDisplayComboBox.SelectedIndex, 0, 5),
            ShowLabelsCheckBox.IsChecked ?? true,
            ShowBoxesCheckBox.IsChecked ?? true);
        if (_annotationDisplayOptions != nextOptions)
        {
            _annotationDisplayOptions = nextOptions;
            _displayRevision++;
            _annotationLayerRevision++;
        }

        _sampleProviderSet.VisualProvider.ApplyOptions(
            (int)_annotationDisplayOptions.LabelDisplay,
            _annotationDisplayOptions.LabelLimit,
            _annotationDisplayOptions.MaximumSeverity,
            _annotationDisplayOptions.Mode,
            _annotationDisplayOptions.OutlineThickness,
            _annotationDisplayOptions.LabelSize,
            _annotationDisplayOptions.ShowLabels,
            _annotationDisplayOptions.ShowBoxes);

        UpdateRasterVisibility();
    }

    private void UpdateRasterVisibility()
    {
        CanvasSurface.RasterVisible = _showBackgroundImages
            || _showImageTiles
            || _showSparseImageTiles
            || _annotationDisplayOptions.ShowBoxes;
    }

    private void OnRegenerateClicked(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnRegenerateClickedAsync, ReportAsyncEventFailure, "scene regeneration");
    }

    private async Task OnRegenerateClickedAsync()
    {
        if (!TryReadGenerationOptions(out var validationError))
        {
            StatusText.Text = validationError;
            return;
        }

        await RegenerateSceneAsync(fitToWidth: true);
    }

    private void OnDebugDumpCacheClicked(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnDebugDumpCacheClickedAsync, ReportAsyncEventFailure, "cache reset");
    }

    private async Task OnDebugDumpCacheClickedAsync()
    {
        var fetchedTileCount = _backgroundTileMaterializer.ResidentCount;
        var dump = $"Cache fetched {fetchedTileCount}/{_tiles.Count}";
        Serilog.Log.Debug(dump);

        foreach (var tile in _tiles)
        {
            tile.ResetImageCache();
        }

        _backgroundTileMaterializer.AdvanceScene();
        _publishedPanes.Clear();
        UpdateCacheStatus();
        StatusText.Text = "Image cache reset. Tiles will regenerate lazily as they come into range.";
        await RequestRenderAsync();
    }

    private void OnExportCacheDiagnosticsClicked(object sender, RoutedEventArgs e)
    {
        SafeAsyncEventHandler.Handle(OnExportCacheDiagnosticsClickedAsync, ReportAsyncEventFailure, "cache diagnostics export");
    }

    private async Task OnExportCacheDiagnosticsClickedAsync()
    {
        var now = Stopwatch.GetTimestamp();
        var last = Volatile.Read(ref _lastDiagnosticsExportTicks);
        if (last != 0 && Stopwatch.GetElapsedTime(last, now) < TimeSpan.FromSeconds(1))
        {
            StatusText.Text = "Diagnostics export is throttled. Try again shortly.";
            return;
        }

        if (Interlocked.CompareExchange(ref _lastDiagnosticsExportTicks, now, last) != last)
        {
            StatusText.Text = "Diagnostics export is throttled. Try again shortly.";
            return;
        }

        var dialog = new SaveFileDialog
        {
            AddExtension = true,
            DefaultExt = ".json",
            FileName = "tile-cache-diagnostics.json",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*"
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var snapshot = _backgroundTileMaterializer.GetDiagnosticsSnapshot(_tileCoordinator.GetCounters().PendingCount);
        await TileCacheDiagnosticsExporter.WriteAsync(dialog.FileName, snapshot, _lifetime.Token);
        StatusText.Text = $"Cache diagnostics exported to {System.IO.Path.GetFileName(dialog.FileName)}";
    }

    private void ReportAsyncEventFailure(Exception exception)
    {
        StatusText.Text = $"Operation failed: {exception.Message}";
    }

    internal void ReportUnhandledException(Exception exception)
    {
        ReportAsyncEventFailure(exception);
    }

    private void UpdateCacheStatus(int? visibleBackgroundTileCount = null)
    {
        var visibleCount = visibleBackgroundTileCount ?? 0;
        var cacheSummary = _backgroundTileMaterializer.DescribeStatus();
        CacheStatusText.Text = cacheSummary;
        // Throttle the debug log: UpdateCacheStatus runs once per rendered frame
        // with a summary that rarely changes. Log only on actual change so a
        // static viewport does not flood the log with identical lines.
        if (_lastCacheSummaryLog != cacheSummary
            || _lastCacheSummaryVisibleCount != visibleCount)
        {
            _lastCacheSummaryLog = cacheSummary;
            _lastCacheSummaryVisibleCount = visibleCount;
            Serilog.Log.Debug("Cache summary: {Summary} (visible backgrounds {Visible})", cacheSummary, visibleCount);
        }
    }

    private DemoSimulationSettings ReadReportSettings() => new()
    {
        SlitCount = (int)Math.Round(SlitCount.Value),
        LeftEdgeFraction = LeftEdge.Value / 100,
        RightEdgeFraction = RightEdge.Value / 100,
        EdgeWanderFraction = EdgeWander.Value / 100
    };

    private bool TryReadGenerationOptions(out string validationError)
    {
        if (LeftEdge.Value >= RightEdge.Value)
        {
            validationError = "Left edge must be to the left of the right edge.";
            return false;
        }
        validationError = string.Empty;

        // The SliderTextBox controls clamp each value to its configured range,
        // so explicit validation here covers the cross-field tile-count bound
        // and the shared tile-dimension contract.
        var columns = (int)Math.Round(TilesXSliderTextBox.Value);
        var rows = (int)Math.Round(TilesYSliderTextBox.Value);
        var pixelWidth = (int)Math.Round(TilePixelWidthSliderTextBox.Value);
        var pixelHeight = (int)Math.Round(TilePixelHeightSliderTextBox.Value);
        var objectsPerTile = (int)Math.Round(ObjectsPerTileSliderTextBox.Value);
        var minimumSparseTilePixelSize = MinimumSparseTilePixelSizeSliderTextBox.Value;
        var seed = (int)Math.Round(GenerationSeedSliderTextBox.Value);

        if (!CanvasUserSettings.ValidateTileColumns(columns))
        {
            validationError = $"Tiles X must be between 1 and {CanvasUserSettings.MaxTileColumns:N0}.";
            return false;
        }

        if (!CanvasUserSettings.ValidateTileRows(rows))
        {
            validationError = $"Tiles Y must be between 1 and {CanvasUserSettings.MaxTileRows:N0}.";
            return false;
        }

        if (!CanvasUserSettings.ValidateTileCount((long)columns * rows))
        {
            validationError = $"Tile count must be between 1 and {CanvasUserSettings.MaxGeneratedTiles:N0}.";
            return false;
        }

        if (!CanvasUserSettings.ValidateTilePixelDimension(pixelWidth)
            || !CanvasUserSettings.ValidateTilePixelDimension(pixelHeight))
        {
            validationError = $"Tile pixel dimensions must be between 1 and {CanvasUserSettings.MaxTilePixelDimension:N0}.";
            return false;
        }

        if (!CanvasUserSettings.ValidateObjectsPerTile(objectsPerTile))
        {
            validationError = $"Objects per tile must be between 0 and {CanvasUserSettings.MaxObjectsPerTile}.";
            return false;
        }

        if (!CanvasUserSettings.ValidateMinimumSparseTilePixelSize(minimumSparseTilePixelSize))
        {
            validationError = "Minimum sparse tile pixel size must be between 0 and 4096.";
            return false;
        }

        _tileColumns = columns;
        _tileRows = rows;
        _tilePixelWidth = pixelWidth;
        _tilePixelHeight = pixelHeight;
        _objectsPerTile = objectsPerTile;
        _minimumSparseTilePixelSize = minimumSparseTilePixelSize;
        _generationSeed = seed;
        return true;
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        SafeAsyncEventHandler.Handle(
            OnClosedAsync,
            exception => StatusText.Text = $"Shutdown failed: {exception.Message}",
            "window shutdown");
    }

    private async Task OnClosedAsync()
    {
        if (Interlocked.Exchange(ref _shutdownStarted, 1) != 0)
        {
            return;
        }

        try { SaveSettings(); }
        catch (Exception exception)
        {
            Log.Error(exception, "Unable to save settings during shutdown");
        }
        _liveTimer.Stop();
        _resizeTimer.Stop();
        _lifetime.Cancel();

        await _renderAction.DisposeAsync();
        await _generationGate.WaitAsync();
        _generationGate.Release();
        CanvasSurface.FramePublished -= OnCanvasFramePublished;
        CanvasSurface.DetachFrameShell();
        foreach (var registration in _paneInterest.Values) registration.Dispose();
        foreach (var buffer in _paneBuffers.Values) buffer.Dispose();
        _backgroundTileMaterializer.Dispose();
        _tileCoordinator.Dispose();
        _generationGate.Dispose();
        _lifetime.Dispose();
    }

    private void SaveSettings()
    {
        if (!_canSaveSettings) return;
        var settings = new CanvasUserSettings
        {
            Simulation = LeftEdge.Value < RightEdge.Value ? ReadReportSettings() : _materialReports.Settings,
            ShowSlits = ShowSlitsCheckBox.IsChecked == true,
            ShowWebEdges = ShowWebEdgesCheckBox.IsChecked == true,
            MarkMissingEdges = ShowMissingCheckBox.IsChecked == true,
            FillOffweb = FillOffwebCheckBox.IsChecked == true,
            ViewCount = _viewNumbers.Count,
            ViewportFollowStates = string.Join(",", MapGrid.Children.Cast<DockPanel>()
                .Select(host => host.Children.OfType<CanvasControl>().Single().FollowLiveEnd ? "1" : "0")),
            ViewportAssignments = string.Join(",", _startupMaps ?? MapGrid.Children.Cast<DockPanel>()
                .Select(host => (int)_selectors[host.Children.OfType<CanvasControl>().Single()].SelectedItem).ToArray()),
            LiveMode = LiveModeCheckBox.IsChecked == true,
            LiveIntervalMilliseconds = (int)Math.Round(LiveInterval.Value),
            MaterialSpeedRowsPerSecond = MaterialSpeed.Value,
            FollowLiveEnd = CanvasSurface.FollowLiveEnd,
            FollowLiveIdleResumeEnabled = FollowLiveIdleResumeCheckBox.IsChecked == true,
            FollowLiveIdleResumeDelaySeconds = (int)Math.Round(FollowLiveIdleDelaySeconds.Value),
            TileColumns = (int)Math.Round(TilesXSliderTextBox.Value),
            TileRows = (int)Math.Round(TilesYSliderTextBox.Value),
            TilePixelWidth = (int)Math.Round(TilePixelWidthSliderTextBox.Value),
            TilePixelHeight = (int)Math.Round(TilePixelHeightSliderTextBox.Value),
            ObjectsPerTile = (int)Math.Round(ObjectsPerTileSliderTextBox.Value),
            MinimumSparseTilePixelSize = MinimumSparseTilePixelSizeSliderTextBox.Value,
            GenerationSeed = (int)Math.Round(GenerationSeedSliderTextBox.Value),
            AnnotationDisplayMode = DisplayModeComboBox.SelectedIndex,
            OutlineThickness = OutlineThicknessSlider.Value,
            LabelSize = LabelSizeSlider.Value,
            MaximumLabelSeverity = (int)Math.Round(MaximumLabelSeveritySliderTextBox.Value),
            LabelDisplay = LabelDisplayComboBox.SelectedIndex,
            ShowLabels = ShowLabelsCheckBox.IsChecked ?? true,
            ShowBoxes = ShowBoxesCheckBox.IsChecked ?? true,
            ShowTileGrid = _showTileGrid,
            ShowImageTiles = _showImageTiles,
            ShowSparseImageTiles = _showSparseImageTiles,
            ShowBackgroundImages = _showBackgroundImages,
            ShowBackgroundTileLabels = _mainViewModel.TileBackgroundSettings.ShowTileLabels,
            BackgroundTargetValue = (byte)Math.Round(_mainViewModel.TileBackgroundSettings.TargetValue),
            BackgroundNoise = (byte)Math.Round(_mainViewModel.TileBackgroundSettings.Noise),
            BackgroundCircleCount = (int)Math.Round(_mainViewModel.TileBackgroundSettings.CircleCount),
            BackgroundNoiseScale = _mainViewModel.TileBackgroundSettings.Scale,
            BackgroundNoiseOctaves = (int)Math.Round(_mainViewModel.TileBackgroundSettings.Octaves),
            BackgroundNoiseLacunarity = _mainViewModel.TileBackgroundSettings.Lacunarity,
            BackgroundNoiseGain = _mainViewModel.TileBackgroundSettings.Gain,
            BackgroundNoiseAmplitude = _mainViewModel.TileBackgroundSettings.Amplitude
        };

        if (!settings.IsValid)
        {
            settings = settings with
            {
                TileColumns = _tileColumns,
                TileRows = _tileRows,
                TilePixelWidth = _tilePixelWidth,
                TilePixelHeight = _tilePixelHeight,
                ObjectsPerTile = _objectsPerTile
            };
        }

        try
        {
            CanvasUserSettingsStore.Save(_settingsPath, settings);
        }
        catch (System.IO.IOException exception)
        {
            Serilog.Log.Warning(exception, "Unable to save canvas settings to {Path}", _settingsPath);
        }
        catch (UnauthorizedAccessException exception)
        {
            Serilog.Log.Warning(exception, "Unable to save canvas settings to {Path}", _settingsPath);
        }
    }

    private void UpdatePixelometer(Point screenPoint)
    {
        if (_tiles.Count == 0)
        {
            return;
        }

        var camera = _camera.Capture();
        var worldX = (screenPoint.X - camera.OffsetX) / camera.ScaleX;
        var worldY = (screenPoint.Y - camera.OffsetY) / camera.ScaleY;
        var worldLine = $"WORLD X {worldX:F1}  Y {worldY:F1}";

        var mipLevel = BackgroundTileMipPolicy.SelectMipLevel(camera);
        // Read through the scene source contract so the read never initiates
        // tile generation (ICW-312 closes ICW-P0-PIXELOMETER-READOUT). When
        // another host supplies a different source, the pixelometer works
        // against the same non-blocking contract.
        var sceneSource = CanvasSurface.SceneSource;
        if (sceneSource is not null
            && sceneSource.TryReadResidentPixel(worldX, worldY, mipLevel, out var sample))
        {
            var finalValue = _showSparseImageTiles ? sample.DisplayValue : sample.Background;
            CanvasSurface.SetPixelometerReadout(
                worldLine,
                sample.TileInfo,
                $"PIXEL {finalValue}  ({sample.TileId}) bg {sample.Background} + defect {sample.Defect}");
            return;
        }

        CanvasSurface.SetPixelometerReadout(worldLine, "TILE --", "PIXEL --");
    }

    private void BeginBusyOperation()
    {
        if (Interlocked.Increment(ref _busyOperationCount) == 1)
        {
            Dispatcher.Invoke(() => CanvasSurface.SetBusyIndicatorVisible(true));
        }
    }

    private void EndBusyOperation()
    {
        if (Interlocked.Decrement(ref _busyOperationCount) <= 0)
        {
            Interlocked.Exchange(ref _busyOperationCount, 0);
            Dispatcher.Invoke(() => CanvasSurface.SetBusyIndicatorVisible(false));
        }
    }

    private sealed record AnnotationDisplayOptions(
        AnnotationBoxRenderMode Mode,
        double OutlineThickness,
        double LabelSize,
        int LabelLimit,
        int MaximumSeverity,
        AnnotationLabelDisplay LabelDisplay,
        bool ShowLabels,
        bool ShowBoxes)
    {
        public static AnnotationDisplayOptions Default { get; } = new(
            AnnotationBoxRenderMode.Outline,
            2,
            8.5,
            512,
            CanvasUserSettings.DefaultMaximumLabelSeverity,
            AnnotationLabelDisplay.Class,
            true,
            true);
    }
}
