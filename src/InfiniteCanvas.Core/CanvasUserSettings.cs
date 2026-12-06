using System.Text.Json;

namespace InfiniteCanvas.Core;

public sealed record CanvasUserSettings : CanvasDisplaySettings
{
    public const int CurrentVersion = 2;
    public const int MaxViewports = 16;
    public const int MaxViewportListLength = MaxViewports * 5;
    public const int MaxViews = 4096;

    /// <summary>
    /// Upper bound for objects per tile, shared with
    /// <see cref="InfiniteCanvas.Rendering.SampleImageGenerator.MaxObjectsPerTile"/>.
    /// Tests assert the two constants stay equal.
    /// </summary>
    public const int MaxObjectsPerTile = 256;

    public const int MaxGeneratedTiles = 131_072;

    public const int MaxTileColumns = 32;

    public const int MaxTileRows = 65_536;

    public const int DefaultTilePixelWidth = 8192;

    public const int DefaultTilePixelHeight = 4096;

    public const int MaxTilePixelDimension = 16_384;

    public const double DefaultMinimumSparseTilePixelSize = 0;

    public const double LegacyDefaultMinimumSparseTilePixelSize = 96;

    public const int DefaultAnnotationLabelLimit = 512;

    public const int MaxAnnotationLabelLimit = 4096;

    public const int DefaultLiveIntervalMilliseconds = 200;

    public const int MinLiveIntervalMilliseconds = 100;

    public const int MaxLiveIntervalMilliseconds = 5000;

    public const double DefaultMaterialSpeedRowsPerSecond = 0.25;

    public const double MinMaterialSpeedRowsPerSecond = 0.05;

    public const double MaxMaterialSpeedRowsPerSecond = 2;

    public const int DefaultFollowLiveIdleResumeDelaySeconds = 30;

    public const int MinFollowLiveIdleResumeDelaySeconds = 1;

    public const int MaxFollowLiveIdleResumeDelaySeconds = 600;

    public const int DefaultMaximumLabelSeverity = 3;

    public const int MaxLabelSeverity = 3;

    public const byte MaxBackgroundNoise = 128;

    [System.Text.Json.Serialization.JsonIgnore]
    public DemoSimulationSettings Simulation { get; init; } = new();

    public int Version { get; init; } = CurrentVersion;
    public int ViewCount { get => Simulation.ViewCount; init => Simulation = Simulation with { ViewCount = value }; }
    public double MaterialSpeedRowsPerSecond { get => Simulation.MaterialSpeedRowsPerSecond; init => Simulation = Simulation with { MaterialSpeedRowsPerSecond = value }; }
    public int TileColumns { get => Simulation.TileColumns; init => Simulation = Simulation with { TileColumns = value }; }
    public int TileRows { get => Simulation.TileRows; init => Simulation = Simulation with { TileRows = value }; }
    public int TilePixelWidth { get => Simulation.TilePixelWidth; init => Simulation = Simulation with { TilePixelWidth = value }; }
    public int TilePixelHeight { get => Simulation.TilePixelHeight; init => Simulation = Simulation with { TilePixelHeight = value }; }
    public int ObjectsPerTile { get => Simulation.ObjectsPerTile; init => Simulation = Simulation with { ObjectsPerTile = value }; }
    public int GenerationSeed { get => Simulation.GenerationSeed; init => Simulation = Simulation with { GenerationSeed = value }; }
    public bool ShowBackgroundTileLabels { get => Simulation.ShowBackgroundTileLabels; init => Simulation = Simulation with { ShowBackgroundTileLabels = value }; }
    public byte BackgroundTargetValue { get => Simulation.BackgroundTargetValue; init => Simulation = Simulation with { BackgroundTargetValue = value }; }
    public byte BackgroundNoise { get => Simulation.BackgroundNoise; init => Simulation = Simulation with { BackgroundNoise = value }; }
    public int BackgroundCircleCount { get => Simulation.BackgroundCircleCount; init => Simulation = Simulation with { BackgroundCircleCount = value }; }
    public double BackgroundNoiseScale { get => Simulation.BackgroundNoiseScale; init => Simulation = Simulation with { BackgroundNoiseScale = value }; }
    public int BackgroundNoiseOctaves { get => Simulation.BackgroundNoiseOctaves; init => Simulation = Simulation with { BackgroundNoiseOctaves = value }; }
    public double BackgroundNoiseLacunarity { get => Simulation.BackgroundNoiseLacunarity; init => Simulation = Simulation with { BackgroundNoiseLacunarity = value }; }
    public double BackgroundNoiseGain { get => Simulation.BackgroundNoiseGain; init => Simulation = Simulation with { BackgroundNoiseGain = value }; }
    public double BackgroundNoiseAmplitude { get => Simulation.BackgroundNoiseAmplitude; init => Simulation = Simulation with { BackgroundNoiseAmplitude = value }; }

    public static bool ValidateObjectsPerTile(int value) => value is >= 0 and <= MaxObjectsPerTile;

    public static bool ValidateTileColumns(int value) => value is >= 1 and <= MaxTileColumns;

    public static bool ValidateTileRows(int value) => value is >= 1 and <= MaxTileRows;

    public static bool ValidateTileCount(long value) => value is > 0 and <= MaxGeneratedTiles;

    public static bool ValidateTilePixelDimension(int value) => value is > 0 and <= MaxTilePixelDimension;

    public static bool ValidateMinimumSparseTilePixelSize(double value) =>
        double.IsFinite(value) && value is >= 0 and <= 4096;

    public static bool ValidateAnnotationLabelLimit(int value) =>
        value is >= 1 and <= MaxAnnotationLabelLimit;

    public static bool ValidateMaximumLabelSeverity(int value) =>
        value is >= 0 and <= MaxLabelSeverity;

    public static bool ValidateLiveIntervalMilliseconds(int value) =>
        value is >= MinLiveIntervalMilliseconds and <= MaxLiveIntervalMilliseconds;

    public static bool ValidateMaterialSpeedRowsPerSecond(double value) =>
        double.IsFinite(value) && value is >= MinMaterialSpeedRowsPerSecond and <= MaxMaterialSpeedRowsPerSecond;

    public static bool ValidateFollowLiveIdleResumeDelaySeconds(int value) =>
        value is >= MinFollowLiveIdleResumeDelaySeconds and <= MaxFollowLiveIdleResumeDelaySeconds;

    public bool IsValid =>
        Version == CurrentVersion
        && ViewCount is >= 1 and <= MaxViews
        && IsBoundedViewportList(ViewportAssignments)
        && IsBoundedViewportList(ViewportFollowStates)
        && Simulation.SlitCount is >= 0 and <= 128
        && Simulation.LeftEdgeFraction >= 0 && Simulation.RightEdgeFraction <= 1
        && Simulation.LeftEdgeFraction < Simulation.RightEdgeFraction
        && Simulation.EdgeWanderFraction is >= 0 and <= 0.5
        && ValidateLiveIntervalMilliseconds(LiveIntervalMilliseconds)
        && ValidateMaterialSpeedRowsPerSecond(MaterialSpeedRowsPerSecond)
        && ValidateFollowLiveIdleResumeDelaySeconds(FollowLiveIdleResumeDelaySeconds)
        && ValidateTileColumns(TileColumns)
        && ValidateTileRows(TileRows)
        && ValidateTileCount((long)TileColumns * TileRows)
        && ValidateTilePixelDimension(TilePixelWidth)
        && ValidateTilePixelDimension(TilePixelHeight)
        && ValidateObjectsPerTile(ObjectsPerTile)
        && AnnotationDisplayMode is >= 0 and <= 2
        && OutlineThickness is >= 1 and <= 6
        && LabelSize is >= 8 and <= 20
        && LabelDisplay is >= 0 and <= 5
        && ValidateAnnotationLabelLimit(AnnotationLabelLimit)
        && ValidateMaximumLabelSeverity(MaximumLabelSeverity)
        && BackgroundNoise <= MaxBackgroundNoise
        && BackgroundCircleCount is >= 0 and <= 8
        && BackgroundNoiseScale is >= 0.01 and <= 8
        && BackgroundNoiseOctaves is >= 1 and <= 12
        && BackgroundNoiseLacunarity is >= 0.1 and <= 8
        && BackgroundNoiseGain is >= 0 and <= 1
        && BackgroundNoiseAmplitude is >= 0 and <= 4
        && ValidateMinimumSparseTilePixelSize(MinimumSparseTilePixelSize);

    private static bool IsBoundedViewportList(string? value) =>
        value is { Length: <= MaxViewportListLength } &&
        value.Count(character => character == ',') < MaxViewports;
}

public static class CanvasUserSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public static CanvasUserSettings Load(string path) => LoadForEditing(path, out _);

    public static CanvasUserSettings LoadForEditing(string path, out bool canSave)
    {
        canSave = false;
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            using var document = JsonDocument.Parse(File.ReadAllText(path));
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return new();
            var version = 1;
            if (root.TryGetProperty("Version", out var schema) &&
                (schema.ValueKind != JsonValueKind.Number || !schema.TryGetInt32(out version))) return new();
            if (version is < 1 or > CanvasUserSettings.CurrentVersion) return new();

            CanvasUserSettings? settings;
            if (root.TryGetProperty("DemoSimulation", out var demo))
            {
                if (!root.TryGetProperty("Display", out var display) ||
                    display.ValueKind != JsonValueKind.Object || demo.ValueKind != JsonValueKind.Object) return new();
                var simulation = demo.Deserialize<DemoSimulationSettings>()!;
                if (demo.TryGetProperty(nameof(simulation.MaterialWidth), out var width))
                {
                    if (width.ValueKind != JsonValueKind.Number || !width.TryGetInt32(out var pixels) ||
                        simulation.TileColumns < 1 || pixels % simulation.TileColumns != 0) return new();
                    simulation = simulation with { TilePixelWidth = pixels / simulation.TileColumns };
                }
                settings = display.Deserialize<CanvasUserSettings>()! with { Simulation = simulation };
            }
            else
            {
                if (version != 1) return new();
                settings = root.Deserialize<CanvasUserSettings>();
            }

            if (version == 1 && settings?.MinimumSparseTilePixelSize == CanvasUserSettings.LegacyDefaultMinimumSparseTilePixelSize)
                settings = settings with { MinimumSparseTilePixelSize = CanvasUserSettings.DefaultMinimumSparseTilePixelSize };
            settings = settings is null ? null : settings with { Version = CanvasUserSettings.CurrentVersion };
            if (settings is not { IsValid: true })
            {
                return new CanvasUserSettings();
            }

            canSave = true;
            return settings;
        }
        catch (IOException exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            canSave = true;
            return new();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            return new CanvasUserSettings();
        }
    }

    public static void Save(string path, CanvasUserSettings settings)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        ArgumentNullException.ThrowIfNull(settings);
        if (!settings.IsValid)
        {
            throw new ArgumentException("Settings values are outside the supported range.", nameof(settings));
        }

        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var temporaryPath = path + ".tmp";
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(new { settings.Version, Display = (CanvasDisplaySettings)settings, DemoSimulation = settings.Simulation }, SerializerOptions));
        File.Move(temporaryPath, path, true);
    }
}
