namespace InfiniteCanvas.Core;

public record CanvasDisplaySettings
{
    public string ViewportAssignments { get; init; } = "1,2";
    public string ViewportFollowStates { get; init; } = "";
    public bool LiveMode { get; init; }
    public int LiveIntervalMilliseconds { get; init; } = CanvasUserSettings.DefaultLiveIntervalMilliseconds;
    public bool FollowLiveEnd { get; init; }
    public bool FollowLiveIdleResumeEnabled { get; init; } = true;
    public int FollowLiveIdleResumeDelaySeconds { get; init; } = CanvasUserSettings.DefaultFollowLiveIdleResumeDelaySeconds;
    public int AnnotationDisplayMode { get; init; }
    public double OutlineThickness { get; init; } = 2;
    public double LabelSize { get; init; } = 8.5;
    public int LabelDisplay { get; init; }
    public int AnnotationLabelLimit { get; init; } = CanvasUserSettings.DefaultAnnotationLabelLimit;
    public int MaximumLabelSeverity { get; init; } = CanvasUserSettings.DefaultMaximumLabelSeverity;
    public bool ShowLabels { get; init; } = true;
    public bool ShowBoxes { get; init; } = true;
    public bool ShowSlits { get; init; } = true;
    public bool ShowWebEdges { get; init; } = true;
    public bool MarkMissingEdges { get; init; } = true;
    public bool FillOffweb { get; init; } = true;
    public bool ShowTileGrid { get; init; } = false;
    public bool ShowSparseImageTiles { get; init; } = true;
    public bool ShowImageTiles { get; init; } = true;
    public bool ShowBackgroundImages { get; init; } = true;
    public double MinimumSparseTilePixelSize { get; init; } = CanvasUserSettings.DefaultMinimumSparseTilePixelSize;
}
