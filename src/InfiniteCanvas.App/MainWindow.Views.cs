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

    private void LoadViewConfiguration(CanvasUserSettings settings)
    {
        _viewNumbers.Clear();
        for (int i = 1; i <= Math.Clamp(settings.ViewCount, 1, 4096); i++)
            _viewNumbers.Add(i);
        _startupMaps = settings.ViewportAssignments is { Length: > 0 } saved
            ? saved.Split(',').Select(value => int.TryParse(value, out var view) && view >= 1 && view <= _viewNumbers.Count ? view : 1).ToArray()
            : [1];
        _selectors[CanvasSurface].SelectedIndex = _startupMaps[0] - 1;
        UpdateViewCount();
    }

    private void RestoreMaps()
    {
        if (_startupMaps == null) return;
        foreach (var view in _startupMaps.Skip(1)) AddMap(view - 1);
        _startupMaps = null;
    }

    private void AddSelector(DockPanel host, CanvasControl pane, int initialIndex)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4) };
        var selector = new ComboBox { ItemsSource = _viewNumbers, MinWidth = 62 };
        bar.Children.Add(new Label { Content = "View", Target = selector });
        bar.Children.Add(selector);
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
        public SpatialBounds SceneBounds => owner.SceneBounds;
        public CanvasFrameIdentity Identity => owner.CaptureFrameIdentity(0, SessionId);
        public int TotalItemCount => Index.Count;
        public event EventHandler<CanvasSceneChangedEventArgs>? SceneChanged;
        public void NotifyChanged() => SceneChanged?.Invoke(this, new CanvasSceneChangedEventArgs(Identity));
        public IReadOnlyList<ICanvasItem> QueryVisible(SpatialBounds region) => Index.Query(region);
        public IReadOnlyList<ICanvasItem> QueryPoint(double x, double y) => QueryVisible(new SpatialBounds(x, y, 0.01, 0.01));
        public bool TryReadResidentPixel(double x, double y, int mip, out CanvasPixelSample sample) =>
            owner.TryReadPixel(this, Tiles, x, y, mip, out sample);

        public async Task EnsureRowsAsync(CancellationToken token)
        {
            if (owner._liveOptions is not { } layout || owner._tiles.Count == 0) return;
            var index = Index;
            var first = Tiles.Count / layout.Columns;
            var end = owner._tiles.Count / layout.Columns;
            if (first < end)
            {
                var template = owner._tiles[0];
                var options = layout with { Seed = unchecked(layout.Seed + number * 7919), TileIdPrefix = $"V{number}-TILE-" };
                var batch = await Task.Run(() =>
                {
                    var rows = new List<SampleImageTile>();
                    for (int row = first; row < end; row++)
                    {
                        token.ThrowIfCancellationRequested();
                        rows.AddRange(SampleImageGenerator.GenerateNextRow(options, row, template));
                    }
                    return rows;
                }, token);
                if (index != Index) return;
                Tiles.AddRange(batch);
                owner._backgroundTileSource.AppendTiles(batch);
                foreach (var tile in batch) owner._tileBoundsById[tile.Id] = tile.Bounds;
                foreach (var defect in batch.SelectMany(tile => tile.Annotations).OrderBy(a => a.Bounds.Y))
                    _pending.Enqueue(defect);
            }
            var arrived = new List<SampleAnnotation>();
            while (_pending.TryPeek(out var mark) && mark.Bounds.Y <= SceneBounds.Bottom)
                arrived.Add(_pending.Dequeue());
            if (arrived.Count == 0) return;
            index.AddRange(arrived);
            _unindexed += arrived.Count;
            if (first == 0 || _unindexed >= 4096)
            {
                _unindexed = 0;
                await index.PublishSnapshotAsync(token);
            }
        }

        public void Reset()
        {
            owner._backgroundTileSource.RemoveTiles(Tiles);
            foreach (var tile in Tiles) owner._tileBoundsById.TryRemove(tile.Id, out _);
            Tiles.Clear();
            _pending.Clear();
            _unindexed = 0;
            Index = NewIndex();
        }
    }
}
