using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;
using InfiniteCanvas.Spatial;

namespace InfiniteCanvas.App;

public partial class MainWindow
{
    private readonly ObservableCollection<int> _viewNumbers = [1, 2];
    private readonly Dictionary<CanvasControl, ComboBox> _selectors = [];
    private readonly Dictionary<int, GeneratedView> _otherViews = [];

    private int[]? _startupMaps;
    private bool[] _startupFollowStates = [];

    private void LoadViewConfiguration(CanvasUserSettings settings)
    {
        _startupFollowStates = settings.ViewportFollowStates.Split(',').Select(value => value == "1").ToArray();
        if (settings.ViewportFollowStates.Length == 0) _startupFollowStates = [settings.FollowLiveEnd];
        _viewNumbers.Clear();
        for (int i = 1; i <= settings.ViewCount; i++)
            _viewNumbers.Add(i);
        _startupMaps = settings.ViewportAssignments is { Length: > 0 } saved
            ? saved.Split(',').Select(value => int.TryParse(value, out var view) && view >= 1 && view <= _viewNumbers.Count ? view : 1).ToArray()
            : [1];
        _selectors[CanvasSurface].SelectedIndex = _startupMaps[0] - 1;
        CanvasSurface.SetFollowLiveEnd(_startupFollowStates.Length > 0 && _startupFollowStates[0]);
        UpdateViewCount();
    }

    private void RestoreMaps()
    {
        if (_startupMaps == null) return;
        for (var i = 1; i < _startupMaps.Length; i++)
            AddMap(_startupMaps[i] - 1, i < _startupFollowStates.Length && _startupFollowStates[i]);
        _startupMaps = null;
    }

    private void AddSelector(DockPanel host, CanvasControl pane, int initialIndex)
    {
        var bar = new WrapPanel { Margin = new Thickness(4) };
        bar.Children.Add(new TextBlock
        {
            Text = "View:",
            Foreground = (System.Windows.Media.Brush)FindResource("PrimaryTextBrush"),
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 4, 0)
        });
        var selector = new ComboBox { ItemsSource = _viewNumbers, MinWidth = 95, ItemStringFormat = "View {0}" };
        bar.Children.Add(selector);
        var follow = new Button { Margin = new Thickness(6, 0, 0, 0), MinWidth = 70 };
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(ContentControl.ContentProperty, "▶ Play"));
        style.Setters.Add(new Setter(ToolTipProperty, "Follow this viewport to the live end"));
        var playing = new DataTrigger
        {
            Binding = new System.Windows.Data.Binding(nameof(CanvasControl.FollowLiveEnd)) { Source = pane },
            Value = true
        };
        playing.Setters.Add(new Setter(ContentControl.ContentProperty, "Ⅱ Pause"));
        playing.Setters.Add(new Setter(ToolTipProperty, "Pause this viewport"));
        style.Triggers.Add(playing);
        follow.Style = style;
        follow.Click += (_, _) => pane.SetFollowLiveEnd(!pane.FollowLiveEnd);
        bar.Children.Add(follow);
        AddPixelometer(bar, pane, pane, showDetails: pane == CanvasSurface);
        pane.SetBinding(CanvasControl.FollowLiveIdleResumeEnabledProperty,
            new System.Windows.Data.Binding("IsChecked") { Source = FollowLiveIdleResumeCheckBox });
        pane.SetBinding(CanvasControl.FollowLiveIdleResumeDelaySecondsProperty,
            new System.Windows.Data.Binding("Value") { Source = FollowLiveIdleDelaySeconds });
        DockPanel.SetDock(bar, Dock.Top);
        host.Children.Insert(0, bar);
        _selectors.Add(pane, selector);
        selector.SelectionChanged += (_, _) =>
        {
            if (selector.SelectedItem is not int number) return;
            ICanvasSceneSource source = this;
            if (number > 1)
            {
                if (!_otherViews.TryGetValue(number, out var feed))
                    _otherViews[number] = feed = new GeneratedView(this, number);
                source = feed;
            }
            if (ReferenceEquals(pane.SceneSource, source)) return;
            if (_paneInterest.TryGetValue(pane, out var interest))
                SuspendPane(pane, interest);
            pane.SetSelection(null);
            pane.SceneSource = source;
            _publishedPanes.Remove(pane);
            if (IsLoaded) OnCanvasViewportChanged(pane, EventArgs.Empty);
        };
        selector.SelectedIndex = initialIndex;
    }

    private void UpdateViewCount()
    {
        ViewCountText.Text = $"Views: {_viewNumbers.Count}";
        RemoveViewButton.IsEnabled = _viewNumbers.Count > 1;
    }

    private void OnAddView(object sender, RoutedEventArgs e)
    {
        if (_viewNumbers.Count >= CanvasUserSettings.MaxViews) return;
        _viewNumbers.Add(_viewNumbers.Count + 1);
        UpdateViewCount();
    }

    private void OnRemoveView(object sender, RoutedEventArgs e)
    {
        var number = _viewNumbers.Count;
        if (number <= 1) return;
        foreach (var selector in _selectors.Values)
            if (Equals(selector.SelectedItem, number)) selector.SelectedIndex = 0;
        _viewNumbers.RemoveAt(number - 1);
        if (_otherViews.Remove(number, out var feed)) feed.Reset();
        UpdateViewCount();
    }

    private sealed class GeneratedView(MainWindow owner, int number) : ICanvasSceneSource
    {
        public string SessionId { get; } = Guid.NewGuid().ToString("N");
        public List<SampleImageTile> Tiles { get; } = [];
        public LiveSpatialIndexService<SampleAnnotation> Index { get; private set; } = NewIndex();
        private static LiveSpatialIndexService<SampleAnnotation> NewIndex() => new(new StrTreeSpatialIndexBuilder<SampleAnnotation>());
        private readonly Queue<SampleAnnotation> _pending = new();
        private int _unindexed;
        private Task? _indexRefresh;
        public SpatialBounds SceneBounds => owner.SceneBounds;
        public CanvasFrameIdentity Identity => owner.CaptureFrameIdentity(0, SessionId);
        public int TotalItemCount => Index.Count;
        public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;
        public void NotifyChanged() => SceneChanged?.Invoke(this, new CanvasSceneChangedEventArgs(Identity));
        public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds viewport) => Index.Query(viewport);
        public IReadOnlyList<ICanvasItem> QueryPoint(double worldX, double worldY) =>
            QueryVisible(new SpatialBounds(worldX, worldY, 0.01, 0.01));
        public bool TryReadResidentPixel(double worldX, double worldY, int mipLevel, out CanvasPixelSample sample) =>
            owner.TryReadPixel(this, Tiles, worldX, worldY, mipLevel, out sample);

        private Task? _preparation;

        public Task EnsureRowsAsync()
        {
            if (_preparation is { IsCompleted: false }) return _preparation;
            _preparation = PrepareRowsAsync(owner._lifetime.Token);
            return _preparation;
        }

        private async Task PrepareRowsAsync(CancellationToken token)
        {
            if (owner._liveOptions is not { } layout || owner._tiles.Count == 0) return;
            var index = Index;
            var first = Tiles.Count / layout.Columns;
            var end = owner._tiles.Count / layout.Columns;
            if (first < end)
            {
                var template = owner._tiles[0];
                var initialBottom = SceneBounds.Bottom;
                var options = layout with { Seed = unchecked(layout.Seed + number * 7919), TileIdPrefix = $"V{number}-TILE-" };
                if (first == 0) await owner._coldFeedSlots.WaitAsync(token);
                try
                {
                    if (index != Index) return;
                    var prepared = await Task.Run(async () =>
                    {
                        var rows = new List<SampleImageTile>();
                        for (int row = first; row < end; row++)
                        {
                            token.ThrowIfCancellationRequested();
                            rows.AddRange(SampleImageGenerator.GenerateNextRow(options, row, template));
                        }
                        var defects = rows.SelectMany(tile => tile.Annotations);
                        LiveSpatialIndexService<SampleAnnotation>? initialIndex = null;
                        if (first == 0)
                        {
                            var indexed = new List<SampleAnnotation>();
                            var pending = new List<SampleAnnotation>();
                            foreach (var defect in defects)
                            {
                                if (defect.Bounds.Y <= initialBottom) indexed.Add(defect);
                                else pending.Add(defect);
                            }
                            initialIndex = NewIndex();
                            initialIndex.AddRange(indexed);
                            await initialIndex.PublishSnapshotAsync(token).ConfigureAwait(false);
                            defects = pending;
                        }
                        return (Tiles: rows, Pending: defects.OrderBy(item => item.Bounds.Y).ToArray(), InitialIndex: initialIndex);
                    }, token);
                    if (index != Index) return;
                    owner._backgroundTileSource.AppendTiles(prepared.Tiles);
                    Tiles.AddRange(prepared.Tiles);
                    if (prepared.InitialIndex is { } initialized) Index = index = initialized;
                    foreach (var defect in prepared.Pending) _pending.Enqueue(defect);
                }
                finally
                {
                    if (first == 0) owner._coldFeedSlots.Release();
                }
            }
            var arrived = new List<SampleAnnotation>();
            while (_pending.TryPeek(out var mark) && mark.Bounds.Y <= SceneBounds.Bottom)
                arrived.Add(_pending.Dequeue());
            index.AddRange(arrived);
            _unindexed += arrived.Count;
            _indexRefresh = ScheduleIndexRefresh(index, _indexRefresh, ref _unindexed, token);
        }

        public void Reset()
        {
            owner._backgroundTileSource.RemoveTiles(Tiles);
            Tiles.Clear();
            _pending.Clear();
            _unindexed = 0;
            _indexRefresh = null;
            Index = NewIndex();
            _preparation = null;
        }
    }
}
