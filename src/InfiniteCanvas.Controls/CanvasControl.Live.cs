using System.Windows;
using System.Windows.Threading;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl
{
    public static readonly DependencyProperty FollowLiveEndProperty = DependencyProperty.Register(
        nameof(FollowLiveEnd), typeof(bool), typeof(CanvasControl),
        new PropertyMetadata(false, OnLiveConfigurationChanged));

    /// <summary>Follow the bottom edge of a growing vertical inspection strip.</summary>
    public bool FollowLiveEnd
    {
        get => (bool)GetValue(FollowLiveEndProperty);
        set => SetValue(FollowLiveEndProperty, value);
    }

    private ICanvasSceneSource? _liveSource;
    private int _liveUpdateQueued;

    private static void OnLiveConfigurationChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
    {
        ((CanvasControl)owner).ConnectLiveSource();
    }

    private void DisconnectLiveSource()
    {
        if (_liveSource is { } source)
        {
            source.SceneChanged -= OnLiveSceneChanged;
            _liveSource = null;
        }
    }

    private void ConnectLiveSource()
    {
        DisconnectLiveSource();
        if (IsLoaded && FollowLiveEnd && SceneSource is { } source)
        {
            _liveSource = source;
            source.SceneChanged += OnLiveSceneChanged;
            QueueLiveUpdate();
        }
    }

    private void OnLiveSceneChanged(object? sender, CanvasSceneChangedEventArgs args) => QueueLiveUpdate();

    private void QueueLiveUpdate()
    {
        if (Interlocked.Exchange(ref _liveUpdateQueued, 1) != 0) return;

        Dispatcher.InvokeAsync(() =>
        {
            Interlocked.Exchange(ref _liveUpdateQueued, 0);
            if (_liveSource is not { } source) return;

            var bounds = source.SceneBounds;
            var size = GetViewportSize();
            if (bounds.Width <= 0 || bounds.Height <= 0 || size.Width < 1 || size.Height < 1) return;

            ViewModel.SetSceneBounds(bounds);
            ViewModel.ApplyZoomFloor(size.Width, size.Height);
            var delta = ViewportScrollbarPolicy.ComputePanDelta(ViewModel.Camera.Capture(), bounds,
                size.Width, size.Height, ViewportScrollbarAxis.Vertical, 1);
            ViewModel.Camera.Pan(0, delta);
            SetViewportSize(size.Width, size.Height);
            ViewportChanged?.Invoke(this, EventArgs.Empty);
        }, DispatcherPriority.Render);
    }
}
