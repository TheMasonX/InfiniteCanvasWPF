namespace InfiniteCanvas.Rendering;

/// <summary>
/// Materializes source-neutral background payloads without blocking the caller.
/// </summary>
public sealed class BackgroundTileMaterializer : IDisposable
{
    private readonly IBackgroundTileSource _source;
    private readonly TileWorkCoordinator _coordinator;
    private readonly long _maxBytes;
    private Guid _activeCacheId = Guid.NewGuid();
    private readonly Lock _gate = new();
    private readonly Dictionary<BackgroundTileCacheKey, CacheEntry> _resident = new();
    private readonly Dictionary<BackgroundTileCacheKey, TileAttempt> _inFlight = new();
    private readonly Dictionary<BackgroundTileCacheKey, (int Count, long Timestamp)> _failures = new();
    private readonly TimeProvider _clock;
    private const int MaxAttempts = 3;
    private readonly HashSet<BackgroundTileCacheKey> _pinnedKeys = new();
    private long _usedBytes;
    private long _admissionRejectionCount;
    private long _staleCompletionCount;
    private long _cancellationCount;
    private int _sceneEpoch;
    private int _evictionCount;
    private DateTimeOffset _lastResetAtUtc = DateTimeOffset.UtcNow;
    private bool _disposed;

    public BackgroundTileMaterializer(IBackgroundTileSource source, TileWorkCoordinator coordinator, long maxBytes)
        : this(source, coordinator, maxBytes, TimeProvider.System)
    {
    }

    public BackgroundTileMaterializer(IBackgroundTileSource source, TileWorkCoordinator coordinator,
        long maxBytes, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(coordinator);
        if (maxBytes <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxBytes));
        }

        _source = source;
        _coordinator = coordinator;
        _maxBytes = maxBytes;
        _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    }

    public long UsedBytes
    {
        get
        {
            lock (_gate)
            {
                return _usedBytes;
            }
        }
    }

    public long MaxBytes => _maxBytes;

    public Guid ActiveCacheId
    {
        get { lock (_gate) return _activeCacheId; }
    }

    public int EvictionCount
    {
        get
        {
            lock (_gate)
            {
                return _evictionCount;
            }
        }
    }

    public int ReservationCount
    {
        get
        {
            lock (_gate)
            {
                return _resident.Count + _inFlight.Count;
            }
        }
    }

    public int ResidentCount
    {
        get
        {
            lock (_gate)
            {
                return _resident.Count;
            }
        }
    }

    public void SetPinnedKeys(IEnumerable<BackgroundTileCacheKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _pinnedKeys.Clear();
            _pinnedKeys.UnionWith(keys);
        }
    }

    public bool TryGetResident(BackgroundTileRequest request, out BackgroundTilePayload payload)
    {
        lock (_gate)
        {
            if (_resident.TryGetValue(request.CacheKey, out var entry))
            {
                payload = entry.Payload;
                return true;
            }
        }

        payload = null!;
        return false;
    }

    public bool TryGetBestResident(BackgroundTileRequest request, out BackgroundTilePayload payload)
    {
        lock (_gate)
        {
            var key = request.CacheKey;
            if (_resident.TryGetValue(key, out var exact))
            {
                payload = exact.Payload;
                return true;
            }

            // Probe only this tile's mip family, closest first. Prefer the finer
            // payload when two resident levels are equally far from the request.
            for (var distance = 1; distance <= BackgroundTileMipPolicy.MaxMipLevel; distance++)
            {
                var finer = key.MipLevel - distance;
                var coarser = key.MipLevel + distance;
                if ((finer >= 0 && _resident.TryGetValue(key with { MipLevel = finer }, out var entry))
                    || (coarser <= BackgroundTileMipPolicy.MaxMipLevel
                        && _resident.TryGetValue(key with { MipLevel = coarser }, out entry)))
                {
                    payload = entry.Payload;
                    return true;
                }
            }
        }

        payload = null!;
        return false;
    }

    /// <summary>
    /// Requests a payload. Equal cache keys share one source operation.
    /// </summary>
    public bool Request(
        BackgroundTileRequest request,
        object claimantId,
        CancellationToken claimantToken,
        Action<BackgroundTilePayload>? onCompleted = null,
        Action<Exception>? onFailed = null)
    {
        ArgumentNullException.ThrowIfNull(claimantId);

        var byteCost = request.GetByteLength();
        BackgroundTilePayload residentPayload;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_resident.TryGetValue(request.CacheKey, out var resident))
            {
                residentPayload = resident.Payload;
            }
            else
            {
                // Keep the resident check and coordinator admission in one transaction.
                // A completion cannot publish between those steps and strand a new waiter.
                return RequestMissingTile(request, byteCost, claimantId, claimantToken, onCompleted, onFailed);
            }
        }

        onCompleted?.Invoke(residentPayload);
        return true;
    }

    private bool RequestMissingTile(BackgroundTileRequest request, int byteCost, object claimantId,
        CancellationToken claimantToken, Action<BackgroundTilePayload>? onCompleted, Action<Exception>? onFailed)
    {
        var key = request.CacheKey;
        var ownsReservation = !_inFlight.TryGetValue(key, out var attempt);
        if (ownsReservation)
        {
            if (_failures.TryGetValue(key, out var failure) &&
                (failure.Count >= MaxAttempts || RetryDelay(failure) > TimeSpan.Zero))
                return false;

            if (byteCost <= _maxBytes) EvictForAdmission(byteCost, key);
            if (byteCost > _maxBytes - _usedBytes)
            {
                _admissionRejectionCount++;
                return false;
            }

            _usedBytes += byteCost;
            attempt = new TileAttempt(_sceneEpoch, byteCost);
            _inFlight.Add(key, attempt);
        }

        var registeredAttempt = attempt!;
        try
        {
            var accepted = _coordinator.Request(
                key,
                async token =>
                {
                    var sourcePayload = await _source.ResolveAsync(request, token).ConfigureAwait(false);
                    if (sourcePayload.Request.CacheKey != key ||
                        (sourcePayload.Width, sourcePayload.Height) != request.CanonicalDimensions)
                    {
                        throw new InvalidOperationException("The source returned a payload for a different tile request.");
                    }
                    return sourcePayload.OwnedPixels.ToArray();
                },
                claimantId,
                claimantToken,
                onCompleted: (_, pixels) => NotifyCompleted(request, registeredAttempt, pixels, onCompleted),
                onFailed: (_, error) =>
                {
                    // A claimant may join after the prior work-level failure removed its reservation.
                    // Release any replacement reservation that joined that same terminal work item.
                    RecordWorkFailure(key, registeredAttempt, error, countCancellation: false);
                    onFailed?.Invoke(error);
                },
                onWorkAdmitted: () =>
                {
                    if (!ownsReservation && _inFlight.TryGetValue(key, out var current) && current == registeredAttempt)
                    {
                        registeredAttempt = new TileAttempt(current.Epoch, current.ByteCost);
                        _inFlight[key] = registeredAttempt;
                    }
                },
                onWorkCompleted: (_, pixels) => Complete(request, registeredAttempt, pixels),
                onWorkFailed: (_, error) => RecordWorkFailure(key, registeredAttempt, error));

            if (!accepted && ownsReservation) ReleaseInFlight(key, registeredAttempt);
            return accepted;
        }
        catch
        {
            if (ownsReservation) ReleaseInFlight(key, registeredAttempt);
            throw;
        }
    }

    public void AdvanceScene()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sceneEpoch++;
            _resident.Clear();
            _failures.Clear();
            _inFlight.Clear();
            _usedBytes = 0;
            _activeCacheId = Guid.NewGuid();
            _evictionCount = 0;
            _admissionRejectionCount = 0;
            _staleCompletionCount = 0;
            _cancellationCount = 0;
            _lastResetAtUtc = DateTimeOffset.UtcNow;

            // Keep invalidation and coordinator cancellation in one gate. This
            // prevents a same-key request from coalescing onto pre-reset work.
            _coordinator.CancelAll();
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _resident.Clear();
            _failures.Clear();
            _inFlight.Clear();
            _usedBytes = 0;
            _activeCacheId = Guid.NewGuid();
            _evictionCount = 0;
            _lastResetAtUtc = DateTimeOffset.UtcNow;
        }

        _coordinator.CancelAll();
    }

    private BackgroundTilePayload? Complete(
        BackgroundTileRequest request, TileAttempt attempt, byte[] pixels, bool countStale = true)
    {
        var key = request.CacheKey;
        try
        {
            lock (_gate)
            {
                if (!_disposed && attempt.Epoch == _sceneEpoch)
                {
                    if (attempt.AcceptedPayload is { } published) return published;
                    if (_inFlight.TryGetValue(key, out var current) && current == attempt)
                    {
                        var payload = new BackgroundTilePayload(request, pixels, ownsPixels: true);
                        _inFlight.Remove(key);
                        _failures.Remove(key);
                        _resident[key] = new CacheEntry(payload);
                        attempt.AcceptedPayload = payload;
                        return payload;
                    }
                }

                if (countStale) _staleCompletionCount++;
                return null;
            }
        }
        catch (Exception error)
        {
            RecordWorkFailure(key, attempt, error);
            return null;
        }
    }

    private void NotifyCompleted(BackgroundTileRequest request, TileAttempt attempt, byte[] pixels,
        Action<BackgroundTilePayload>? onCompleted)
    {
        // Retain the accepted result for each waiter even if the resident cache evicts it.
        // If eviction raced coordinator retirement, a new reservation may join this result.
        if (Complete(request, attempt, pixels, countStale: false) is { } payload) onCompleted?.Invoke(payload);
    }

    public TimeSpan? GetRetryDelay(BackgroundTileCacheKey key)
    {
        lock (_gate)
        {
            return _failures.TryGetValue(key, out var failure) && failure.Count < MaxAttempts
                ? TimeSpan.FromTicks(Math.Max(0, RetryDelay(failure).Ticks))
                : null;
        }
    }

    private TimeSpan RetryDelay((int Count, long Timestamp) failure) =>
        TimeSpan.FromMilliseconds(250 * failure.Count) - _clock.GetElapsedTime(failure.Timestamp);

    private void RecordWorkFailure(BackgroundTileCacheKey key, TileAttempt attempt, Exception error,
        bool countCancellation = true)
    {
        lock (_gate)
        {
            if (countCancellation && error is OperationCanceledException) _cancellationCount++;
            if (!_inFlight.TryGetValue(key, out var current) || current != attempt) return;
            if (error is not OperationCanceledException)
            {
                _failures.TryGetValue(key, out var previous);
                _failures[key] = (previous.Count + 1, _clock.GetTimestamp());
            }
            ReleaseInFlight(key, attempt);
        }
    }

    // Call only while holding the cache gate.
    private void ReleaseInFlight(BackgroundTileCacheKey key, TileAttempt attempt)
    {
        if (_inFlight.TryGetValue(key, out var current) && current == attempt)
        {
            _inFlight.Remove(key);
            _usedBytes -= attempt.ByteCost;
        }
    }

    private sealed class TileAttempt(int epoch, int byteCost)
    {
        public int Epoch { get; } = epoch;
        public int ByteCost { get; } = byteCost;
        public BackgroundTilePayload? AcceptedPayload { get; set; }
    }

    private void EvictForAdmission(long byteCost, BackgroundTileCacheKey requestedKey)
    {
        while (byteCost > _maxBytes - _usedBytes)
        {
            var candidate = _resident.FirstOrDefault(pair =>
                !pair.Key.Equals(requestedKey) && !_pinnedKeys.Contains(pair.Key));
            if (candidate.Value is null)
            {
                return;
            }

            _resident.Remove(candidate.Key);
            _usedBytes -= candidate.Value.Payload.ByteCost;
            _evictionCount++;
        }
    }

    public TileCacheDiagnosticsSnapshot GetDiagnosticsSnapshot(int queuedWorkCount = 0)
    {
        lock (_gate)
        {
            var variants = _resident.Values
                .Select(entry => new TileCacheVariantDiagnostics(
                    entry.Payload.Request.CacheKey,
                    entry.Payload.ByteCost,
                    true))
                .ToArray();
            var reservationCount = _resident.Count + _inFlight.Count;

            return new TileCacheDiagnosticsSnapshot(
                _activeCacheId,
                variants.Select(variant => variant.Key.TileId).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
                variants,
                queuedWorkCount,
                reservationCount,
                _evictionCount,
                _lastResetAtUtc,
                _usedBytes,
                _maxBytes,
                _inFlight.Count,
                _admissionRejectionCount,
                _staleCompletionCount,
                _cancellationCount);
        }
    }

    public string DescribeStatus()
    {
        const long gibibyte = 1024L * 1024 * 1024;
        lock (_gate)
        {
            var reservationCount = _resident.Count + _inFlight.Count;
            return $"Cache {_usedBytes / (double)gibibyte:F2} GiB/{_maxBytes / (double)gibibyte:F2} GiB  |  "
                + $"{_resident.Count:N0} tiles  |  {reservationCount:N0} variants  |  {_evictionCount:N0} evictions";
        }
    }

    private sealed record CacheEntry(BackgroundTilePayload Payload);
}
