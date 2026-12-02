namespace InfiniteCanvas.Tests;

[TestFixture]
public sealed class AnnotationOverlayPoolingWiringTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();

    [Test]
    public void CanvasControl_UsesRetainedAnnotationVisualsAndUnregistersStaleEntries()
    {
        var controlCode = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.Controls", "CanvasControl.Annotations.cs"));
        var providerCode = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.Rendering", "AnnotationLabelProvider.cs"));
        var appCode = File.ReadAllText(Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.App", "MainWindow.xaml.cs"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(controlCode, Does.Contain("Dictionary<string, CanvasAnnotationOverlayState>"));
            Assert.That(controlCode, Does.Contain("MaxDetachedAnnotationOverlayStates = 256"));
            Assert.That(controlCode, Does.Contain("_detachedAnnotationOverlayStates.TryPop"));
            Assert.That(controlCode, Does.Contain("AreEquivalentAnnotationItems"));
            Assert.That(controlCode, Does.Contain("annotationLayer.Children.Clear();"));
            Assert.That(controlCode, Does.Contain("_lastAnnotationItems = null;"));
            Assert.That(controlCode, Does.Contain("_selectionOutlineAnimator.Apply"));
            Assert.That(controlCode, Does.Contain("SelectedAnnotationZIndex = int.MaxValue"));
            Assert.That(controlCode, Does.Contain("state.Outline.Width = width"));
            Assert.That(controlCode, Does.Contain("Canvas.SetZIndex"));
            Assert.That(controlCode, Does.Contain("UnregisterItemVisual(pair.Value.Element)"));
            Assert.That(controlCode, Does.Contain("new FontFamily(\"Consolas\")"));
            Assert.That(providerCode, Does.Contain("AnnotationLabelProvider"));
            Assert.That(providerCode, Does.Contain("AnnotationFeaturePresenter.BuildTooltipContent(annotation)"));
            Assert.That(appCode, Does.Contain("showAnnotationBoxes: _annotationDisplayOptions.ShowBoxes,"));
            Assert.That(appCode, Does.Contain("|| _annotationDisplayOptions.ShowBoxes;"));
            Assert.That(appCode, Does.Not.Contain("UpdateAnnotationLayer(frame.Items"));
        }
    }

    [Test]
    public void WindowsBenchmark_ContainsFreshAndPooledLifecycleCases()
    {
        var benchmark = File.ReadAllText(Path.Combine(
            RepositoryRoot,
            "benchmarks",
            "InfiniteCanvas.Benchmarks",
            "AnnotationOverlayPoolingBenchmarks.Windows.cs"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(benchmark, Does.Contain("RecreateDetachedStates"));
            Assert.That(benchmark, Does.Contain("ReuseDetachedStates"));
            Assert.That(benchmark, Does.Contain("ApartmentState.STA"));
            Assert.That(benchmark, Does.Contain("Children.Add"));
            Assert.That(benchmark, Does.Contain("Children.Remove"));
        }
    }

    [Test]
    public void WindowsBenchmark_ContainsHighCountRasterCases()
    {
        var benchmark = File.ReadAllText(Path.Combine(
            RepositoryRoot,
            "benchmarks",
            "InfiniteCanvas.Benchmarks",
            "AnnotationRasterBenchmarks.Windows.cs"));

        using (Assert.EnterMultipleScope())
        {
            Assert.That(benchmark, Does.Contain("100_000"));
            Assert.That(benchmark, Does.Contain("1_000_000"));
            Assert.That(benchmark, Does.Contain("showAnnotationBoxes: true"));
            Assert.That(benchmark, Does.Contain("showSparseImageTiles: false"));
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "InfiniteCanvasWPF.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new DirectoryNotFoundException("Repository root was not found.");
    }
}