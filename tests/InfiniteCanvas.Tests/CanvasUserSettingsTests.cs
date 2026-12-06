using InfiniteCanvas.Core;

namespace InfiniteCanvas.Tests;

[TestFixture]
public class CanvasUserSettingsTests
{
    [Test]
    public void RejectedSchemaAndExcessivePaneCountDisableSaving()
    {
        var path = Path.GetTempFileName();
        try
        {
            var future = """{"Version":999,"Display":{},"DemoSimulation":{}}""";
            File.WriteAllText(path, future);
            CanvasUserSettingsStore.LoadForEditing(path, out var canSave);
            Assert.That(canSave, Is.False);
            Assert.That(File.ReadAllText(path), Is.EqualTo(future));

            var assignments = string.Join(",", Enumerable.Repeat(1, CanvasUserSettings.MaxViewports + 1));
            File.WriteAllText(path, $$"""{"ViewportAssignments":"{{assignments}}"}""");
            CanvasUserSettingsStore.LoadForEditing(path, out canSave);
            Assert.That(canSave, Is.False);
        }
        finally { File.Delete(path); }
    }

    [Test]
    public void CurrentSchemaPreservesAnExplicitThresholdOf96()
    {
        var path = Path.GetTempFileName();
        try
        {
            CanvasUserSettingsStore.Save(path, new CanvasUserSettings { MinimumSparseTilePixelSize = 96 });
            Assert.That(CanvasUserSettingsStore.LoadForEditing(path, out var canSave).MinimumSparseTilePixelSize,
                Is.EqualTo(96));
            Assert.That(canSave, Is.True);
        }
        finally { File.Delete(path); }
    }

    [Test]
    public void LegacyMaterialSettingsMigrateToSimulationAndKeepRefreshWithDisplay()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"TileColumns":4,"TilePixelWidth":640,"MaterialSpeedRowsPerSecond":1.5,"LiveIntervalMilliseconds":350}""");
            var settings = CanvasUserSettingsStore.Load(path);
            CanvasUserSettingsStore.Save(path, settings);
            using var json = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            var display = json.RootElement.GetProperty("Display");
            var simulation = json.RootElement.GetProperty("DemoSimulation");
            Assert.That(simulation.GetProperty("MaterialWidth").GetInt32(), Is.EqualTo(2560));
            Assert.That(simulation.GetProperty("MaterialSpeedRowsPerSecond").GetDouble(), Is.EqualTo(1.5));
            Assert.That(display.GetProperty("LiveIntervalMilliseconds").GetInt32(), Is.EqualTo(350));
            Assert.That(display.TryGetProperty("MaterialSpeedRowsPerSecond", out _), Is.False);
            Assert.That(CanvasUserSettingsStore.Load(path), Is.EqualTo(settings));
        }
        finally { File.Delete(path); }
    }

    [Test]
    public void SaveAndLoad_RoundTripsValidSettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"InfiniteCanvas-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        var expected = new CanvasUserSettings
        {
            ViewCount = 3,
            ViewportAssignments = "3,1,3,2",
            TileColumns = 4,
            TileRows = 10,
            TilePixelWidth = 640,
            TilePixelHeight = 320,
            ObjectsPerTile = 7,
            GenerationSeed = 42,
            AnnotationDisplayMode = 2,
            OutlineThickness = 3.5,
            LabelSize = 9,
            LabelDisplay = 1,
            AnnotationLabelLimit = 1024,
            ShowLabels = false,
            ShowBoxes = false,
            ShowTileGrid = false,
            ShowSparseImageTiles = false,
            ShowImageTiles = false,
            ShowBackgroundImages = false,
            ShowBackgroundTileLabels = false,
            BackgroundTargetValue = 160,
            MinimumSparseTilePixelSize = 128
        };

        try
        {
            CanvasUserSettingsStore.Save(path, expected);

            Assert.That(CanvasUserSettingsStore.Load(path), Is.EqualTo(expected));
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public void SaveAndLoad_RoundTripsLayerVisibilitySettings()
    {
        var directory = Path.Combine(Path.GetTempPath(), $"InfiniteCanvas-{Guid.NewGuid():N}");
        var path = Path.Combine(directory, "settings.json");
        var settings = new CanvasUserSettings
        {
            ShowTileGrid = false,
            ShowSparseImageTiles = false,
            ShowImageTiles = false,
            ShowBackgroundImages = false,
            ShowBackgroundTileLabels = false,
            BackgroundTargetValue = 160
        };

        try
        {
            CanvasUserSettingsStore.Save(path, settings);
            var loaded = CanvasUserSettingsStore.Load(path);

            using (Assert.EnterMultipleScope())
            {
                Assert.That(loaded.ShowTileGrid, Is.False);
                Assert.That(loaded.ShowSparseImageTiles, Is.False);
                Assert.That(loaded.ShowImageTiles, Is.False);
                Assert.That(loaded.ShowBackgroundImages, Is.False);
                Assert.That(loaded.ShowBackgroundTileLabels, Is.False);
                Assert.That(loaded.BackgroundTargetValue, Is.EqualTo(160));
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [Test]
    public void Load_ReturnsDefaultsForMalformedOrInvalidSettings()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{ invalid json");
            Assert.That(CanvasUserSettingsStore.Load(path), Is.EqualTo(new CanvasUserSettings()));

            File.WriteAllText(path, "{\"Version\":1,\"TileColumns\":0}");
            Assert.That(CanvasUserSettingsStore.Load(path), Is.EqualTo(new CanvasUserSettings()));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Load_ReturnsDefaultsWhenObjectsPerTileExceedsGeneratorLimit()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"Version\":1,\"ObjectsPerTile\":500}");

            var loaded = CanvasUserSettingsStore.Load(path);

            Assert.That(loaded, Is.EqualTo(new CanvasUserSettings()));
            Assert.That(CanvasUserSettings.ValidateObjectsPerTile(500), Is.False);
            Assert.That(CanvasUserSettings.ValidateObjectsPerTile(CanvasUserSettings.MaxObjectsPerTile), Is.True);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void TileGenerationBounds_UseConfiguredLimitsAndDefaults()
    {
        var settings = new CanvasUserSettings();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CanvasUserSettings.MaxGeneratedTiles, Is.EqualTo(131_072));
            Assert.That(CanvasUserSettings.ValidateTileColumns(1), Is.True);
            Assert.That(CanvasUserSettings.ValidateTileColumns(CanvasUserSettings.MaxTileColumns), Is.True);
            Assert.That(CanvasUserSettings.ValidateTileColumns(CanvasUserSettings.MaxTileColumns + 1), Is.False);
            Assert.That(CanvasUserSettings.ValidateTileRows(1), Is.True);
            Assert.That(CanvasUserSettings.ValidateTileRows(CanvasUserSettings.MaxTileRows), Is.True);
            Assert.That(CanvasUserSettings.ValidateTileRows(CanvasUserSettings.MaxTileRows + 1), Is.False);
            Assert.That(CanvasUserSettings.ValidateTileCount(131_072), Is.True);
            Assert.That(CanvasUserSettings.ValidateTileCount(131_073), Is.False);
            Assert.That(new CanvasUserSettings { TileColumns = 2, TileRows = 65_536 }.IsValid, Is.True);
            Assert.That(new CanvasUserSettings { TileColumns = 3, TileRows = 65_536 }.IsValid, Is.False);
            Assert.That(settings.TilePixelWidth, Is.EqualTo(8192));
            Assert.That(settings.TilePixelHeight, Is.EqualTo(4096));
            Assert.That(CanvasUserSettings.ValidateTilePixelDimension(1), Is.True);
            Assert.That(CanvasUserSettings.ValidateTilePixelDimension(CanvasUserSettings.MaxTilePixelDimension), Is.True);
            Assert.That(CanvasUserSettings.ValidateTilePixelDimension(CanvasUserSettings.MaxTilePixelDimension + 1), Is.False);
        }
    }

    [Test]
    public void ValidationFunctions_RejectNonFiniteSparseTileThreshold()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(CanvasUserSettings.ValidateMinimumSparseTilePixelSize(double.NaN), Is.False);
            Assert.That(CanvasUserSettings.ValidateMinimumSparseTilePixelSize(double.PositiveInfinity), Is.False);
            Assert.That(CanvasUserSettings.ValidateMinimumSparseTilePixelSize(4096), Is.True);
        }
    }

    [Test]
    public void AnnotationLabelLimit_UsesConfiguredDefaultAndBounds()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(new CanvasUserSettings().AnnotationLabelLimit, Is.EqualTo(512));
            Assert.That(CanvasUserSettings.DefaultAnnotationLabelLimit, Is.EqualTo(512));
            Assert.That(CanvasUserSettings.MaxAnnotationLabelLimit, Is.EqualTo(4096));
            Assert.That(CanvasUserSettings.ValidateAnnotationLabelLimit(1), Is.True);
            Assert.That(CanvasUserSettings.ValidateAnnotationLabelLimit(4096), Is.True);
            Assert.That(CanvasUserSettings.ValidateAnnotationLabelLimit(0), Is.False);
            Assert.That(CanvasUserSettings.ValidateAnnotationLabelLimit(4097), Is.False);
        }
    }

    [Test]
    public void MaximumLabelSeverity_UsesConfiguredDefaultAndBounds()
    {
        Assert.That(new CanvasUserSettings().MaximumLabelSeverity, Is.EqualTo(3));
        Assert.That(CanvasUserSettings.ValidateMaximumLabelSeverity(0), Is.True);
        Assert.That(CanvasUserSettings.ValidateMaximumLabelSeverity(3), Is.True);
        Assert.That(CanvasUserSettings.ValidateMaximumLabelSeverity(-1), Is.False);
        Assert.That(CanvasUserSettings.ValidateMaximumLabelSeverity(4), Is.False);
    }

    [Test]
    public void DefaultMinimumSparseTilePixelSize_AllowsBackgroundTilesAtAnyProjectedSize()
    {
        var settings = new CanvasUserSettings();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(CanvasUserSettings.DefaultMinimumSparseTilePixelSize, Is.EqualTo(0));
            Assert.That(settings.MinimumSparseTilePixelSize, Is.EqualTo(CanvasUserSettings.DefaultMinimumSparseTilePixelSize));
        }
    }

    [Test]
    public void Load_MigratesHistoricalNestedVersionOneWithoutLosingOtherSettings()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """
                {
                  "Version": 1,
                  "Display": {
                    "MinimumSparseTilePixelSize": 96,
                    "LiveIntervalMilliseconds": 320,
                    "ViewportAssignments": "2,1"
                  },
                  "DemoSimulation": { "TileColumns": 4, "MaterialWidth": 2560 }
                }
                """);

            var loaded = CanvasUserSettingsStore.LoadForEditing(path, out var canSave);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(canSave, Is.True);
                Assert.That(loaded.Version, Is.EqualTo(CanvasUserSettings.CurrentVersion));
                Assert.That(loaded.MinimumSparseTilePixelSize, Is.EqualTo(CanvasUserSettings.DefaultMinimumSparseTilePixelSize));
                Assert.That(loaded.LiveIntervalMilliseconds, Is.EqualTo(320));
                Assert.That(loaded.ViewportAssignments, Is.EqualTo("2,1"));
                Assert.That(loaded.TilePixelWidth, Is.EqualTo(640));
            }
            CanvasUserSettingsStore.Save(path, loaded);
            Assert.That(CanvasUserSettingsStore.Load(path), Is.EqualTo(loaded));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public void Load_MigratesPreviousBackgroundTileDefaultToUnlimited()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{\"Version\":1,\"MinimumSparseTilePixelSize\":96}");

            var loaded = CanvasUserSettingsStore.Load(path);

            Assert.That(loaded.MinimumSparseTilePixelSize, Is.EqualTo(CanvasUserSettings.DefaultMinimumSparseTilePixelSize));
        }
        finally
        {
            File.Delete(path);
        }
    }
}
