using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using InfiniteCanvas.App;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;

internal static class Probe
{
    [STAThread]
    private static void Main(string[] args)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
        if (args is ["--simd"])
        {
            SimdRasterProbe.Run();
            return;
        }
        var anchorPan = args.ElementAtOrDefault(0) == "--anchor-pan";
        var pointerPan = args.ElementAtOrDefault(0) == "--pointer-pan";
        var scrollbarScrub = args.ElementAtOrDefault(0) == "--scrollbar-scrub";
        var panProfile = anchorPan || pointerPan || scrollbarScrub;
        var offset = panProfile ? 1 : 0;
        var expectedArguments = panProfile ? 5 : 2;
        if (args.Length != expectedArguments || !int.TryParse(args[offset + 1], out var rows) || rows is < 32 or > 8192)
            throw new ArgumentException(anchorPan
                ? "Specify a pan profile mode, output directory, tile rows, worker count, and duration seconds."
                : "Specify an output directory and a tile row count from 32 to 8192.");
        var outputDirectory = args[offset];
        var workerCount = panProfile && int.TryParse(args[offset + 2], out var configuredWorkers) ? Math.Clamp(configuredWorkers, 1, 4) : 4;
        var durationSeconds = panProfile && int.TryParse(args[offset + 3], out var configuredDuration) ? Math.Clamp(configuredDuration, 5, 300) : 30;
        if (panProfile) AppContext.SetData("InfiniteCanvas.TileWorkerCount", workerCount);

        var settingsPath = Path.Combine(Path.GetFullPath(outputDirectory), "fixture.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settingsPath)!);
        CanvasUserSettingsStore.Save(settingsPath, new CanvasUserSettings
        {
            ViewCount = panProfile ? 1 : 5,
            ViewportAssignments = panProfile ? "1" : "1,1,1",
            ViewportFollowStates = panProfile ? "0" : "0,0,0",
            TileColumns = panProfile ? 4 : 2,
            TileRows = rows,
            TilePixelWidth = panProfile ? 8192 : 1024,
            TilePixelHeight = panProfile ? 4096 : 1024,
            ObjectsPerTile = panProfile ? 16 : 8,
            GenerationSeed = 1234,
            MaterialSpeedRowsPerSecond = 2
        });
        AppContext.SetData("InfiniteCanvas.DemoSettingsPath", settingsPath);

        using var process = Process.GetCurrentProcess();
        var app = new App();
        app.InitializeComponent();
        app.Dispatcher.BeginInvoke(async () =>
        {
            try
            {
                var window = (MainWindow)app.MainWindow;
                var grid = (UniformGrid)window.FindName("MapGrid");
                var liveToggle = (CheckBox)window.FindName("LiveModeCheckBox");
                liveToggle.IsChecked = false;
                var primary = (CanvasControl)window.FindName("CanvasSurface");
                var expectedViewports = panProfile ? 1 : 3;
                for (var i = 0; i < 300 && (grid.Children.Count != expectedViewports || primary.ViewModel.VisibleItems.Count == 0); i++)
                    await Task.Delay(100);
                if (grid.Children.Count != expectedViewports || primary.ViewModel.VisibleItems.Count == 0)
                    throw new TimeoutException($"The {expectedViewports}-viewport fixture did not become ready.");
                if (panProfile)
                {
                    if (anchorPan) await RunAnchorPanAsync(window, primary, liveToggle, process, workerCount, durationSeconds);
                    else if (pointerPan) await RunPointerPanAsync(window, primary, process, workerCount, durationSeconds);
                    else await RunScrollbarScrubAsync(window, primary, process, durationSeconds);
                    Environment.Exit(0);
                    return;
                }
                var host = (DockPanel)grid.Children[1];
                var secondary = host.Children.OfType<CanvasControl>().Single();
                secondary.SetFollowLiveEnd(false);
                primary.SetFollowLiveEnd(false);
                var selector = host.Children.OfType<WrapPanel>().Single().Children.OfType<ComboBox>().Single();
                var y = window.SceneBounds.Y + 20_000;
                var height = 5_000d;
                primary.ShowVerticalRange(y, height);
                await Task.Delay(500);
                Console.WriteLine("trial,foreground_ms,cold_feed_ms,heartbeat_p95_ms,heartbeat_max_ms,ticks,cpu_ms,allocated_bytes,private_bytes,working_set_bytes");
                liveToggle.IsChecked = true;
                for (var i = 0; i < 4; i++)
                {
                    process.Refresh();
                    var startCpu = process.TotalProcessorTime;
                    var startAllocated = GC.GetTotalAllocatedBytes(precise: true);
                    var secondFrame = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                    var firstFrame = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
                    var expectedTop = y += 2000;
                    var watch = Stopwatch.StartNew();
                    var secondaryMs = 0d;
                    var gaps = new List<double>();
                    var previousTick = watch.Elapsed.TotalMilliseconds;
                    var heartbeat = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
                    heartbeat.Tick += (_, _) =>
                    {
                        var now = watch.Elapsed.TotalMilliseconds;
                        gaps.Add(now - previousTick);
                        previousTick = now;
                    };
                    heartbeat.Start();
                    var observedTop = double.NaN;
                    void First(object? sender, CanvasFrame frame)
                    {
                        observedTop = frame.Viewport.Y;
                        if (Math.Abs(observedTop - expectedTop) < 5)
                            firstFrame.TrySetResult(watch.Elapsed.TotalMilliseconds);
                    }
                    void Second(object? sender, CanvasFrame frame)
                    {
                        if (frame.Identity.SourceSessionId != secondary.SceneSource?.Identity.SourceSessionId || secondFrame.Task.IsCompleted)
                            return;
                        secondaryMs = watch.Elapsed.TotalMilliseconds;
                        secondFrame.TrySetResult();
                    }
                    primary.FramePublished += First;
                    secondary.FramePublished += Second;
                    selector.SelectedIndex = i + 1;
                    primary.ShowVerticalRange(expectedTop, height);
                    double firstMs;
                    try
                    {
                        firstMs = await firstFrame.Task.WaitAsync(TimeSpan.FromSeconds(10));
                        await secondFrame.Task.WaitAsync(TimeSpan.FromSeconds(20));
                    }
                    catch (TimeoutException error)
                    {
                        throw new TimeoutException($"Trial {i + 1}: expected top {expectedTop}, published {observedTop}, cold frame {secondFrame.Task.IsCompleted}.", error);
                    }
                    finally
                    {
                        heartbeat.Stop();
                        primary.FramePublished -= First;
                        secondary.FramePublished -= Second;
                    }
                    if (gaps.Count == 0)
                        throw new InvalidOperationException("The trial completed without any dispatcher heartbeat samples.");
                    var ordered = gaps.Order().ToArray();
                    process.Refresh();
                    var cpu = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
                    var allocated = GC.GetTotalAllocatedBytes(precise: true) - startAllocated;
                    Console.WriteLine($"{i + 1},{firstMs:F2},{secondaryMs:F2},{ordered[(int)Math.Floor((ordered.Length - 1) * 0.95)]:F2},{ordered[^1]:F2},{ordered.Length},{cpu:F2},{allocated},{process.PrivateMemorySize64},{process.WorkingSet64}");
                    await Task.Delay(300);
                }
                Environment.Exit(0);
            }
            catch (Exception error)
            {
                Console.Error.WriteLine(error);
                Environment.Exit(1);
            }
        }, DispatcherPriority.ApplicationIdle);
        app.Run();
    }

    private static async Task RunAnchorPanAsync(MainWindow window, CanvasControl primary, CheckBox liveToggle,
        Process process, int workerCount, int durationSeconds)
    {
        primary.SetFollowLiveEnd(false);
        primary.ViewModel.Camera.Zoom(0.04 / primary.ViewModel.Camera.ScaleX, 0.04 / primary.ViewModel.Camera.ScaleY,
            new ScreenPoint(primary.GetViewportSize().Width / 2, primary.GetViewportSize().Height / 2));
        var baseline = window.SceneBounds.Y + 20_000;
        primary.ShowVerticalRange(baseline, primary.GetViewportSize().Height / 0.04);
        await Task.Delay(500);

        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var origin = typeof(CanvasControl).GetField("_anchorPanOrigin", fields)!;
        var pointer = typeof(CanvasControl).GetField("_anchorPanPointer", fields)!;
        var clock = Stopwatch.StartNew();
        var frames = new List<(double Time, double Y)>();
        var releaseFrame = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = false;
        primary.FramePublished += (_, frame) =>
        {
            frames.Add((clock.Elapsed.TotalMilliseconds, frame.Viewport.Y));
            if (released && !primary.RequiresCompleteFrame && !primary.IsAnchorPanning)
                releaseFrame.TrySetResult(clock.Elapsed.TotalMilliseconds);
        };
        process.Refresh();
        var startCpu = process.TotalProcessorTime;
        var startAllocated = GC.GetTotalAllocatedBytes(precise: true);
        liveToggle.IsChecked = true;
        origin.SetValue(primary, new Point(200, 10));
        pointer.SetValue(primary, new Point(200, primary.GetViewportSize().Height - 10));
        var tick = typeof(CanvasControl).GetMethod("OnAnchorPanTick", fields)!;
        var pulses = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
        pulses.Tick += (_, _) =>
        {
            pointer.SetValue(primary, new Point(200, primary.GetViewportSize().Height - 10));
            tick.Invoke(primary, [null, EventArgs.Empty]);
        };
        pulses.Start();
        await Task.Delay(TimeSpan.FromSeconds(durationSeconds));
        pulses.Stop();
        var releaseAt = clock.Elapsed.TotalMilliseconds;
        var framesAtRelease = frames.Count;
        released = true;
        typeof(CanvasControl).GetMethod("OnViewportMouseRightButtonUp", fields)!
            .Invoke(primary, [primary, new System.Windows.Input.MouseButtonEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Right)
            {
                RoutedEvent = UIElement.MouseRightButtonUpEvent
            }]);
        if (!primary.RequiresCompleteFrame && !primary.IsAnchorPanning)
            releaseFrame.TrySetResult(clock.Elapsed.TotalMilliseconds);
        var releaseFrameTime = await releaseFrame.Task.WaitAsync(TimeSpan.FromSeconds(15));
        clock.Stop();

        var gaps = frames.Select((frame, index) => frame.Time - (index == 0 ? 0 : frames[index - 1].Time)).Order().ToArray();
        double Percentile(double percentile) => gaps.Length == 0 ? 0 : gaps[Math.Clamp((int)Math.Ceiling(percentile * gaps.Length) - 1, 0, gaps.Length - 1)];
        process.Refresh();
        var cpuMilliseconds = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var allocatedBytes = GC.GetTotalAllocatedBytes(precise: true) - startAllocated;
        Console.WriteLine("frames,distinct_positions,gap_p50_ms,gap_p95_ms,gap_max_ms,world_movement,post_release_frames,release_to_complete_ms,cpu_ms,allocated_bytes,private_bytes,working_set_bytes,worker_count,duration_seconds");
        Console.WriteLine($"{frames.Count},{frames.Select(frame => frame.Y).Distinct().Count()},{Percentile(.50):F1},{Percentile(.95):F1},{Percentile(1):F1},{frames.LastOrDefault().Y - frames.FirstOrDefault().Y:F1},{frames.Count - framesAtRelease},{releaseFrameTime - releaseAt:F1},{cpuMilliseconds:F1},{allocatedBytes},{process.PrivateMemorySize64},{process.WorkingSet64},{workerCount},{durationSeconds}");
    }

    private static async Task RunPointerPanAsync(MainWindow window, CanvasControl primary, Process process,
        int workerCount, int durationSeconds)
    {
        primary.SetFollowLiveEnd(false);
        primary.ViewModel.Camera.Zoom(0.04 / primary.ViewModel.Camera.ScaleX, 0.04 / primary.ViewModel.Camera.ScaleY,
            new ScreenPoint(primary.GetViewportSize().Width / 2, primary.GetViewportSize().Height / 2));
        var size = primary.GetViewportSize();
        primary.ShowVerticalRange(window.SceneBounds.Y + 20_000, size.Height / 0.04);
        await Task.Delay(500);

        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var lastPointer = typeof(CanvasControl).GetField("_lastPointerPosition", fields)!;
        var pan = typeof(CanvasControl).GetMethod("UpdatePointerPan", fields)!;
        var pointer = new Point(size.Width / 2, size.Height - 20);
        lastPointer.SetValue(primary, pointer);
        var clock = Stopwatch.StartNew();
        var frames = new List<(double Time, double Y)>();
        var heartbeatGaps = new List<double>();
        var previousHeartbeat = 0d;
        primary.FramePublished += (_, frame) => frames.Add((clock.Elapsed.TotalMilliseconds, frame.Viewport.Y));
        process.Refresh();
        var startCpu = process.TotalProcessorTime;
        var startAllocated = GC.GetTotalAllocatedBytes(precise: true);
        var heartbeat = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
        heartbeat.Tick += (_, _) =>
        {
            var now = clock.Elapsed.TotalMilliseconds;
            heartbeatGaps.Add(now - previousHeartbeat);
            previousHeartbeat = now;
        };
        var pointerPulse = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(8) };
        pointerPulse.Tick += (_, _) =>
        {
            pointer = new Point(pointer.X, pointer.Y - 18);
            pan.Invoke(primary, [pointer]);
        };
        heartbeat.Start();
        pointerPulse.Start();
        await Task.Delay(TimeSpan.FromSeconds(durationSeconds));
        pointerPulse.Stop();
        heartbeat.Stop();
        clock.Stop();

        double Percentile(IEnumerable<double> values, double percentile)
        {
            var sorted = values.Order().ToArray();
            return sorted.Length == 0 ? 0 : sorted[Math.Clamp((int)Math.Ceiling(percentile * sorted.Length) - 1, 0, sorted.Length - 1)];
        }
        process.Refresh();
        var cpu = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - startAllocated;
        Console.WriteLine("frames,distinct_positions,gap_p50_ms,gap_p95_ms,gap_max_ms,world_movement,heartbeat_p95_ms,heartbeat_max_ms,cpu_ms,allocated_bytes,private_bytes,working_set_bytes,worker_count,duration_seconds");
        Console.WriteLine($"{frames.Count},{frames.Select(frame => frame.Y).Distinct().Count()},{Percentile(frames.Select((frame, index) => frame.Time - (index == 0 ? 0 : frames[index - 1].Time)), .5):F1},{Percentile(frames.Select((frame, index) => frame.Time - (index == 0 ? 0 : frames[index - 1].Time)), .95):F1},{Percentile(frames.Select((frame, index) => frame.Time - (index == 0 ? 0 : frames[index - 1].Time)), 1):F1},{frames.LastOrDefault().Y - frames.FirstOrDefault().Y:F1},{Percentile(heartbeatGaps, .95):F1},{Percentile(heartbeatGaps, 1):F1},{cpu:F1},{allocated},{process.PrivateMemorySize64},{process.WorkingSet64},{workerCount},{durationSeconds}");
    }

    private static async Task RunScrollbarScrubAsync(MainWindow window, CanvasControl primary,
        Process process, int durationSeconds)
    {
        primary.SetFollowLiveEnd(false);
        primary.ViewModel.Camera.Zoom(0.04 / primary.ViewModel.Camera.ScaleX, 0.04 / primary.ViewModel.Camera.ScaleY,
            new ScreenPoint(primary.GetViewportSize().Width / 2, primary.GetViewportSize().Height / 2));
        var size = primary.GetViewportSize();
        primary.ShowVerticalRange(window.SceneBounds.Y + 20_000, size.Height / 0.04);
        await Task.Delay(500);

        const System.Reflection.BindingFlags fields = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        var dragAxis = typeof(CanvasControl).GetField("_scrollbarDragAxis", fields)!;
        var scrollbarAxis = Enum.Parse(typeof(ViewportScrollbarAxis), "Vertical");
        dragAxis.SetValue(primary, scrollbarAxis);
        var seek = typeof(CanvasControl).GetMethod("PanToScrollbarPosition", fields)!;
        var ticks = 0;
        var totalTicks = Math.Max(1, durationSeconds * 60);
        var stopwatch = Stopwatch.StartNew();
        var frames = new List<double>();
        var heartbeatGaps = new List<double>();
        var previousHeartbeat = 0d;
        var heartbeat = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
        heartbeat.Tick += (_, _) =>
        {
            var now = stopwatch.Elapsed.TotalMilliseconds;
            heartbeatGaps.Add(now - previousHeartbeat);
            previousHeartbeat = now;
        };
        process.Refresh();
        var startCpu = process.TotalProcessorTime;
        var startAllocated = GC.GetTotalAllocatedBytes(precise: true);
        var scrub = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(16) };
        scrub.Tick += (_, _) =>
        {
            ticks++;
            var fraction = Math.Clamp((double)ticks / totalTicks, 0, 1);
            seek.Invoke(primary, [ViewportScrollbarAxis.Vertical, fraction]);
        };
        var finalFrame = new TaskCompletionSource<double>(TaskCreationOptions.RunContinuationsAsynchronously);
        var released = false;
        var pendingScrollbarPosition = typeof(CanvasControl).GetField("_pendingScrollbarPosition", fields)!;
        var settleProbe = new DispatcherTimer(DispatcherPriority.Input) { Interval = TimeSpan.FromMilliseconds(10) };
        settleProbe.Tick += (_, _) =>
        {
            if (released && !primary.RequiresCompleteFrame && pendingScrollbarPosition.GetValue(primary) is null)
            {
                finalFrame.TrySetResult(stopwatch.Elapsed.TotalMilliseconds);
                settleProbe.Stop();
            }
        };
        void OnFrame(object? sender, CanvasFrame frame) => frames.Add(stopwatch.Elapsed.TotalMilliseconds);
        primary.FramePublished += OnFrame;
        heartbeat.Start();
        scrub.Start();
        await Task.Delay(TimeSpan.FromSeconds(durationSeconds));
        scrub.Stop();
        var scrubCompletedAt = stopwatch.Elapsed.TotalMilliseconds;
        var framesBeforeRelease = frames.Count;
        released = true;
        typeof(CanvasControl).GetMethod("OnScrollbarThumbMouseLeftButtonUp", fields)!
            .Invoke(primary, [primary.FindName("VerticalScrollbarThumb"), new System.Windows.Input.MouseButtonEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            {
                RoutedEvent = UIElement.MouseLeftButtonUpEvent
            }]);
        settleProbe.Start();
        if (!primary.RequiresCompleteFrame && pendingScrollbarPosition.GetValue(primary) is null)
            finalFrame.TrySetResult(stopwatch.Elapsed.TotalMilliseconds);
        var finalFrameMs = await finalFrame.Task.WaitAsync(TimeSpan.FromSeconds(45));
        settleProbe.Stop();
        heartbeat.Stop();
        primary.FramePublished -= OnFrame;
        stopwatch.Stop();
        process.Refresh();
        var sortedGaps = heartbeatGaps.Order().ToArray();
        var cpu = (process.TotalProcessorTime - startCpu).TotalMilliseconds;
        var allocated = GC.GetTotalAllocatedBytes(precise: true) - startAllocated;
        double Percentile(double percentile) => sortedGaps.Length == 0 ? 0 : sortedGaps[Math.Clamp((int)Math.Ceiling(percentile * sortedGaps.Length) - 1, 0, sortedGaps.Length - 1)];
        Console.WriteLine("scrub_ticks,scrub_frames,post_release_frames,scrub_seconds,release_to_complete_ms,heartbeat_p95_ms,heartbeat_max_ms,cpu_ms,allocated_bytes,private_bytes,working_set_bytes");
        Console.WriteLine($"{ticks},{framesBeforeRelease},{frames.Count - framesBeforeRelease},{durationSeconds},{finalFrameMs - scrubCompletedAt:F1},{Percentile(.95):F1},{Percentile(1):F1},{cpu:F1},{allocated},{process.PrivateMemorySize64},{process.WorkingSet64}");
    }
}
