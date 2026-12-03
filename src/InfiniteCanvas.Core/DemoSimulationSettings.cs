namespace InfiniteCanvas.Core;

public record DemoSimulationSettings
{
    public int ViewCount { get; init; } = 2;
    public double MaterialSpeedRowsPerSecond { get; init; } = CanvasUserSettings.DefaultMaterialSpeedRowsPerSecond;
    public int TileColumns { get; init; } = 2;
    public int TileRows { get; init; } = 32;
    [System.Text.Json.Serialization.JsonIgnore]
    public int TilePixelWidth { get; init; } = CanvasUserSettings.DefaultTilePixelWidth;
    public int TilePixelHeight { get; init; } = CanvasUserSettings.DefaultTilePixelHeight;
    public int ObjectsPerTile { get; init; } = 16;
    public int GenerationSeed { get; init; } = 1729;
    public bool ShowBackgroundTileLabels { get; init; } = true;
    public byte BackgroundTargetValue { get; init; } = 128;
    public byte BackgroundNoise { get; init; } = 8;
    public int BackgroundCircleCount { get; init; } = 3;
    public double BackgroundNoiseScale { get; init; } = 1;
    public int BackgroundNoiseOctaves { get; init; } = 5;
    public double BackgroundNoiseLacunarity { get; init; } = 2.5;
    public double BackgroundNoiseGain { get; init; } = 0.6;
    public double BackgroundNoiseAmplitude { get; init; } = 1;
    public int SlitCount { get; init; } = 3;
    public double LeftEdgeFraction { get; init; } = 0.08;
    public double RightEdgeFraction { get; init; } = 0.92;
    public double EdgeWanderFraction { get; init; } = 0.027;
    public int MaterialWidth => TileColumns * TilePixelWidth;
}
