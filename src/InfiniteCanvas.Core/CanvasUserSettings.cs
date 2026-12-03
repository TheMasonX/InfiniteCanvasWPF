using System.Text.Json;

namespace InfiniteCanvas.Core;

public sealed record CanvasUserSettings
{
    public const int CurrentVersion = 1;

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

    public int Version { get; init; } = CurrentVersion;

    public int ViewCount { get; init; } = 2;

    public string ViewportAssignments { get; init; } = "1,2";

    public bool LiveMode { get; init; }

    public int LiveIntervalMilliseconds { get; init; } = DefaultLiveIntervalMilliseconds;

    public double MaterialSpeedRowsPerSecond { get; init; } = DefaultMaterialSpeedRowsPerSecond;

    public bool FollowLiveEnd { get; init; }

    public bool FollowLiveIdleResumeEnabled { get; init; } = true;

    public int FollowLiveIdleResumeDelaySeconds { get; init; } = DefaultFollowLiveIdleResumeDelaySeconds;

    public int TileColumns { get; init; } = 2;

    public int TileRows { get; init; } = 32;

    public int TilePixelWidth { get; init; } = DefaultTilePixelWidth;

    public int TilePixelHeight { get; init; } = DefaultTilePixelHeight;

    public int ObjectsPerTile { get; init; } = 16;

    public int GenerationSeed { get; init; } = 1729;

    public int AnnotationDisplayMode { get; init; }

    public double OutlineThickness { get; init; } = 2;

    public double LabelSize { get; init; } = 8.5;

    public int LabelDisplay { get; init; }

    public int AnnotationLabelLimit { get; init; } = DefaultAnnotationLabelLimit;

    public int MaximumLabelSeverity { get; init; } = DefaultMaximumLabelSeverity;

    public bool ShowLabels { get; init; } = true;

    public bool ShowBoxes { get; init; } = true;

    public bool ShowTileGrid { get; init; } = false;

    public bool ShowSparseImageTiles { get; init; } = true;

    public bool ShowImageTiles { get; init; } = true;

    public bool ShowBackgroundImages { get; init; } = true;

    public bool ShowBackgroundTileLabels { get; init; } = true;

    public byte BackgroundTargetValue { get; init; } = 128;

    public byte BackgroundNoise { get; init; } = 8;

    public int BackgroundCircleCount { get; init; } = 3;

    public double BackgroundNoiseScale { get; init; } = 1;

    public int BackgroundNoiseOctaves { get; init; } = 5;

    public double BackgroundNoiseLacunarity { get; init; } = 2.5;

    public double BackgroundNoiseGain { get; init; } = 0.6;

    public double BackgroundNoiseAmplitude { get; init; } = 1;

    public double MinimumSparseTilePixelSize { get; init; } = DefaultMinimumSparseTilePixelSize;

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
}

public static class CanvasUserSettingsStore
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true
    };

    public static CanvasUserSettings Load(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        try
        {
            if (!File.Exists(path))
            {
                return new CanvasUserSettings();
            }

            var settings = JsonSerializer.Deserialize<CanvasUserSettings>(File.ReadAllText(path), SerializerOptions);
            if (settings is not { IsValid: true })
            {
                return new CanvasUserSettings();
            }

            // Migrate the previous demo default. A valid settings file can
            // outlive a code default, so changing the property initializer
            // alone does not remove the old 96-pixel background gate.
            return settings.MinimumSparseTilePixelSize == CanvasUserSettings.LegacyDefaultMinimumSparseTilePixelSize
                ? settings with { MinimumSparseTilePixelSize = CanvasUserSettings.DefaultMinimumSparseTilePixelSize }
                : settings;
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
        File.WriteAllText(temporaryPath, JsonSerializer.Serialize(settings, SerializerOptions));
        File.Move(temporaryPath, path, true);
    }
}
