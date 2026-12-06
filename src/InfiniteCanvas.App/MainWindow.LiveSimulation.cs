using System.Windows;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;
using InfiniteCanvas.Spatial;

namespace InfiniteCanvas.App;

public partial class MainWindow
{
    private long _liveRunVersion;
    private Task? _liveIndexRefresh;

    private void AccumulateTravel()
    {
        if (!_materialClock.IsRunning) return;
        _pendingRows += _materialClock.Elapsed.TotalSeconds * _rowsPerSecond;
        _materialClock.Restart();
    }

    private void OnMaterialSpeedChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        AccumulateTravel();
        _rowsPerSecond = e.NewValue;
    }

    private void OnLiveModeChanged(object sender, RoutedEventArgs e)
    {
        AccumulateTravel();
        _liveRunVersion++;
        _liveTimer.IsEnabled = LiveModeCheckBox.IsChecked == true;
        if (_liveTimer.IsEnabled) _materialClock.Restart();
        else _materialClock.Reset();
    }

    private Task AppendLiveRowAsync() => AppendLiveRowsAsync((options, row, previous, token) =>
        Task.Run(() => SampleImageGenerator.GenerateNextRow(options, row, previous), token));

    private async Task AppendLiveRowsAsync(
        Func<GeneratorOptions, int, SampleImageTile, CancellationToken, Task<IReadOnlyList<SampleImageTile>>> generateRow)
    {
        if (_liveOptions is not { } options || !_liveTimer.IsEnabled ||
            _lifetime.IsCancellationRequested || !_generationGate.Wait(0)) return;
        try
        {
            AccumulateTravel();
            var travel = _pendingRows;
            if (travel <= 0) return;

            var runVersion = _liveRunVersion;
            var bottom = _sceneBounds.Bottom + travel * options.PixelHeight;
            var firstRow = _tiles.Count / options.Columns;
            var previous = _tiles[^1];
            var stagedRows = new List<IReadOnlyList<SampleImageTile>>();
            while (previous.Bounds.Bottom < bottom)
            {
                var row = firstRow + stagedRows.Count;
                var batch = await generateRow(options, row, previous, _lifetime.Token);
                if (runVersion != _liveRunVersion || _lifetime.IsCancellationRequested) return;
                stagedRows.Add(batch);
                previous = batch[^1];
            }

            // Publish the catch-up without yielding. A stopped or failed generator leaves
            // the tile source, reports, arrivals and scene bounds at the prior revision.
            for (int i = 0; i < stagedRows.Count; i++)
            {
                var batch = stagedRows[i];
                _tiles.AddRange(batch);
                _backgroundTileSource.AppendTiles(batch);
                foreach (var defect in batch.SelectMany(tile => tile.Annotations).OrderBy(item => item.Bounds.Y))
                    _arrivingDefects.Enqueue(defect);
                _materialReports.AppendRow(firstRow + i, batch[0].Bounds.Y, batch[^1].Bounds.Bottom);
            }

            _pendingRows -= travel;
            var arrived = new List<SampleAnnotation>();
            while (_arrivingDefects.TryPeek(out var next) && next.Bounds.Y <= bottom)
                arrived.Add(_arrivingDefects.Dequeue());
            _spatialIndex.AddRange(arrived);
            _sceneBounds = new SpatialBounds(_sceneBounds.X, _sceneBounds.Y, _sceneBounds.Width, bottom - _sceneBounds.Y);
            _materialReports.ExtendTo(_sceneBounds);
            _sceneRevision++;
            _backgroundLayerRevision++;
            _annotationLayerRevision++;
            _defectLayerRevision++;
            _tileGridLayerRevision++;
            _pixelometerRevision++;
            CanvasSurface.ViewModel.SetSceneBounds(_sceneBounds);
            CanvasSurface.RefreshScrollbars();
            SceneSummaryText.Text = $"{_tiles.Count:N0} TILE INSPECTION SCENE ({options.Columns} x {_tiles.Count / options.Columns})";
            SceneChanged?.Invoke(this, new CanvasSceneChangedEventArgs(Identity));
            foreach (var feed in _otherViews.Values) feed.NotifyChanged();
            // Follow mode requests its frame after moving the camera in response to SceneChanged.
            SafeAsyncEventHandler.Handle(RequestRenderAsync, ReportAsyncEventFailure, "live frame refresh");
            _unindexedDefects += arrived.Count;
            _liveIndexRefresh = ScheduleIndexRefresh(_spatialIndex, _liveIndexRefresh, ref _unindexedDefects, _lifetime.Token);
        }
        finally
        {
            _generationGate.Release();
        }
    }

    private static Task? ScheduleIndexRefresh(LiveSpatialIndexService<SampleAnnotation> index,
        Task? previous, ref int arrivals, CancellationToken token)
    {
        if (arrivals < 4096 || previous is { IsCompleted: false }) return previous;
        arrivals = 0;
        return Task.Run(async () =>
        {
            try { await index.PublishSnapshotAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (Exception error) { Serilog.Log.Error(error, "Live index snapshot failed"); }
        }, token);
    }
}
