namespace InfiniteCanvas.Tests;

[TestFixture]
public class LayerVisibilityWiringTests
{
    private static readonly string RepositoryRoot = FindRepositoryRoot();
    private static readonly string MainWindowMarkup = File.ReadAllText(
        Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.App", "MainWindow.xaml"));
    private static readonly string MainWindowCodeBehind = File.ReadAllText(
        Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.App", "MainWindow.xaml.cs"));
    private static readonly string BackgroundSettingsMarkup = File.ReadAllText(
        Path.Combine(RepositoryRoot, "src", "InfiniteCanvas.App", "Controls", "TileBackgroundSettingsView.xaml"));

    [Test]
    public void LayerVisibilitySettings_UseIndependentControlsAndRenderPaths()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(MainWindowMarkup, Does.Contain("ShowLabelsCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("ShowBoxesCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("ShowTileGridCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("ShowImageTilesCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("ShowBackgroundImagesCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("Content=\"Image Tiles\""));
            Assert.That(MainWindowMarkup, Does.Contain("Content=\"Background Image\""));
            Assert.That(MainWindowMarkup, Does.Contain("ShowSparseImageTilesCheckBox"));
            Assert.That(MainWindowMarkup, Does.Contain("Visibility=\"Collapsed\""));
            Assert.That(BackgroundSettingsMarkup, Does.Contain("Show tile labels"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowLabelsCheckBox.IsChecked = settings.ShowLabels;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowBoxesCheckBox.IsChecked = settings.ShowBoxes;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowTileGridCheckBox.IsChecked = settings.ShowTileGrid;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowImageTilesCheckBox.IsChecked = settings.ShowImageTiles;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowBackgroundImagesCheckBox.IsChecked = settings.ShowBackgroundImages;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("ShowBackgroundTileLabels = _mainViewModel.TileBackgroundSettings.ShowTileLabels"));
            Assert.That(MainWindowCodeBehind, Does.Contain("CanvasSurface.RasterVisible = _showBackgroundImages"));
            Assert.That(MainWindowCodeBehind, Does.Contain("UpdateRasterVisibility();"));
            Assert.That(MainWindowCodeBehind, Does.Contain("if (showBackgroundImages) await AdmitTilesAsync"));
            Assert.That(MainWindowCodeBehind, Does.Contain("if (requiresCompleteFrame && showBackgroundImages && frame.ResidentPayloads.Count < tiles.Requests.Length)"));
            Assert.That(MainWindowCodeBehind, Does.Contain("var requiresCompleteFrame = pane.RequiresCompleteFrame;"));
            Assert.That(MainWindowCodeBehind, Does.Contain("tiles.PrefetchRequests"));
            Assert.That(MainWindowCodeBehind, Does.Contain("prefetchDistances.Keys.ToHashSet()"));
            Assert.That(MainWindowCodeBehind, Does.Contain("_paneInterest[pane].Publish(tiles.Interest);"));
            Assert.That(MainWindowCodeBehind, Does.Contain("_interestRegistry.Register()"));
            Assert.That(MainWindowCodeBehind, Does.Contain("_tileCoordinator.CancelAll();"));
            Assert.That(MainWindowCodeBehind, Does.Contain("TryGetBestResident(request, out var payload)"));
            Assert.That(MainWindowCodeBehind, Does.Not.Contain("CreateBackgroundTileRequest(0)"));
            Assert.That(MainWindowCodeBehind, Does.Not.Contain("OnTileBackgroundSettingsChanged"));
            Assert.That(MainWindowCodeBehind, Does.Not.Contain("RegenerateForTileLabelSettingAsync"));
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
