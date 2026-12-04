using System.Windows;
using System.Windows.Threading;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.Controls;

public partial class CanvasControl
{
    public static readonly DependencyProperty FollowLiveEndProperty = DependencyProperty.Register(
        nameof(FollowLiveEnd), typeof(bool), typeof(CanvasControl),
        new PropertyMetadata(false, OnFollowLiveEndChanged));

    public static readonly DependencyProperty FollowLiveIdleResumeEnabledProperty = DependencyProperty.Register(
        nameof(FollowLiveIdleResumeEnabled), typeof(bool), typeof(CanvasControl),
        new PropertyMetadata(true, OnFollowLiveIdleResumeSettingsChanged));

    public static readonly DependencyProperty FollowLiveIdleResumeDelaySecondsProperty = DependencyProperty.Register(
        nameof(FollowLiveIdleResumeDelaySeconds), typeof(int), typeof(CanvasControl),
        new PropertyMetadata(CanvasUserSettings.DefaultFollowLiveIdleResumeDelaySeconds, OnFollowLiveIdleResumeSettingsChanged));

    private readonly DispatcherTimer _followLiveIdleTimer = new(DispatcherPriority.Input);

    /// <summary>Follow the bottom edge of a growing vertical inspection strip.</summary>
    public bool FollowLiveEnd
    {
        get => (bool)GetValue(FollowLiveEndProperty);
        set => SetValue(FollowLiveEndProperty, value);
    }

    public bool FollowLiveIdleResumeEnabled
    {
        get => (bool)GetValue(FollowLiveIdleResumeEnabledProperty);
        set => SetValue(FollowLiveIdleResumeEnabledProperty, value);
    }

    public int FollowLiveIdleResumeDelaySeconds
    {
        get => (int)GetValue(FollowLiveIdleResumeDelaySecondsProperty);
        set => SetValue(FollowLiveIdleResumeDelaySecondsProperty, value);
    }

    private ICanvasSceneSource? _liveSource;
    private int _liveUpdateQueued;
    private bool _navigationPaused;

    public void NotifyFollowLiveControlInteraction() { if (_navigationPaused) RestartFollowLiveIdleTimer(); }

    public void SetFollowLiveEnd(bool follow)
    {
        _navigationPaused = false;
        _followLiveIdleTimer.Stop();
        SetCurrentValue(FollowLiveEndProperty, follow);
    }

    public void PauseFollowLiveEndForManualNavigation() => NotifyManualNavigation();

    private static void OnFollowLiveEndChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
    {
        var control = (CanvasControl)owner;
        control.ConnectLiveSource();
        control._navigationPaused = false;
        control._followLiveIdleTimer.Stop();
    }

    private static void OnFollowLiveIdleResumeSettingsChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
    {
        var control = (CanvasControl)owner;
        if (!control.FollowLiveIdleResumeEnabled)
        {
            control._followLiveIdleTimer.Stop();
            return;
        }

        if (control.IsLoaded && control._navigationPaused)
        {
            control.RestartFollowLiveIdleTimer();
        }
    }

    private void NotifyManualNavigation()
    {
        var resume = FollowLiveEnd || _navigationPaused;
        SetCurrentValue(FollowLiveEndProperty, false);
        _navigationPaused = resume;
        RestartFollowLiveIdleTimer();
    }

    private void RestartFollowLiveIdleTimer()
    {
        _followLiveIdleTimer.Stop();
        if (!FollowLiveIdleResumeEnabled || !_navigationPaused)
        {
            return;
        }

        var delaySeconds = Math.Clamp(
            FollowLiveIdleResumeDelaySeconds,
            CanvasUserSettings.MinFollowLiveIdleResumeDelaySeconds,
            CanvasUserSettings.MaxFollowLiveIdleResumeDelaySeconds);
        _followLiveIdleTimer.Interval = TimeSpan.FromSeconds(delaySeconds);
        _followLiveIdleTimer.Start();
    }

    private void OnFollowLiveIdleTimerTick(object? sender, EventArgs args)
    {
        _followLiveIdleTimer.Stop();
        if (_navigationPaused && FollowLiveIdleResumeEnabled && !FollowLiveEnd)
        {
            SetCurrentValue(FollowLiveEndProperty, true);
        }
    }

    private static void OnSceneSourceChanged(DependencyObject owner, DependencyPropertyChangedEventArgs args)
    {
        var control = (CanvasControl)owner;
        if (args.OldValue is not null)
        {
            control.ClearFrame();
            if (control._frameImage is not null) control._frameImage.Source = null;
            control._lastPublishedIdentity = null;
            control.ViewModel.ApplyFrame(default, 0, 0, []);
            control.SetSceneBounds((args.NewValue as ICanvasSceneSource)?.SceneBounds ?? default);
        }
        control.ConnectLiveSource();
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
