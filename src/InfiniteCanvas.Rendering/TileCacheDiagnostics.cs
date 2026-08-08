namespace InfiniteCanvas.Rendering;

public sealed record TileCacheVariantDiagnostics(
    BackgroundTileCacheKey Key,
    long ByteCost,
    bool IsGenerated);

public sealed record TileCacheDiagnosticsSnapshot(
    Guid ActiveCacheId,
    int ResidentCount,
    IReadOnlyList<TileCacheVariantDiagnostics> ResidentVariants,
    int QueuedWorkCount,
    int ReservationCount,
    int EvictionCount,
    DateTimeOffset LastResetAtUtc,
    long UsedBytes = 0,
    long MaxBytes = 0,
    int InFlightCount = 0,
    long AdmissionRejectionCount = 0,
    long StaleCompletionCount = 0,
    long CancellationCount = 0);
