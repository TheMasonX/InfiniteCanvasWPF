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
    private readonly Dictionary<BackgroundTileCacheKey, int> _inFlightEpochs = new();
    private readonly Dictionary<BackgroundTileCacheKey, long> _inFlightAttemptIds = new();
    private readonly Dictionary<BackgroundTileCacheKey, long> _completedAttemptIds = new();
    private readonly Dictionary<BackgroundTileCacheKey, long> _inFlightCosts = new();
    private readonly Dictionary<BackgroundTileCacheKey, (int Count, long Timestamp)> _failures = new();
    private readonly TimeProvider _clock;
    private const int MaxAttempts = 3;
    private readonly HashSet<BackgroundTileCacheKey> _pinnedKeys = new();
    private long _usedBytes;
    private long _nextAttemptId;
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
                return _resident.Count + _inFlightEpochs.Count;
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

        var dimensions = request.CanonicalDimensions;
        var byteCost = checked((long)dimensions.Width * dimensions.Height);
        int requestEpoch;
        long attemptId = 0;
        long replacementAttemptId = 0;
        var ownsReservation = false;
        BackgroundTilePayload? residentPayload = null;
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_resident.TryGetValue(request.CacheKey, out var resident))
            {
                residentPayload = resident.Payload;
                requestEpoch = _sceneEpoch;
            }
            else if (_inFlightEpochs.TryGetValue(request.CacheKey, out var existingEpoch))
            {
                requestEpoch = existingEpoch;
                attemptId = _inFlightAttemptIds[request.CacheKey];
                replacementAttemptId = ++_nextAttemptId;
            }
            else
            {
                if (_failures.TryGetValue(request.CacheKey, out var failure) &&
                    (failure.Count >= MaxAttempts || RetryDelay(failure) > TimeSpan.Zero))
                    return false;

                EvictForAdmission(byteCost, request.CacheKey);
                if (_usedBytes + byteCost > _maxBytes)
                {
                    _admissionRejectionCount++;
                    return false;
                }

                _usedBytes += byteCost;
                requestEpoch = _sceneEpoch;
                attemptId = ++_nextAttemptId;
                _inFlightEpochs.Add(request.CacheKey, requestEpoch);
                _inFlightAttemptIds.Add(request.CacheKey, attemptId);
                _inFlightCosts.Add(request.CacheKey, byteCost);
                ownsReservation = true;
            }
        }

        if (residentPayload is not null)
        {
            onCompleted?.Invoke(residentPayload);
            return true;
        }

        var callbackAttemptId = attemptId;
        bool accepted;
        lock (_gate)
        {
            accepted = _coordinator.Request(
                request.CacheKey,
                async token =>
                {
                    var sourcePayload = await _source.ResolveAsync(request, token).ConfigureAwait(false);
                    if (sourcePayload.Request.CacheKey != request.CacheKey)
                    {
                        throw new InvalidOperationException("The source returned a payload for a different cache key.");
                    }
                    return sourcePayload.OwnedPixels.ToArray();
                },
                claimantId,
                claimantToken,
                onCompleted: (_, _) => NotifyCompleted(request, requestEpoch, callbackAttemptId, onCompleted),
                onFailed: (_, error) => onFailed?.Invoke(error),
                onWorkAdmitted: () =>
                {
                    if (ownsReservation)
                    {
                        return;
                    }

                    if (!_disposed
                        && _inFlightEpochs.TryGetValue(request.CacheKey, out var currentEpoch)
                        && currentEpoch == requestEpoch)
                    {
                        _inFlightAttemptIds[request.CacheKey] = replacementAttemptId;
                        callbackAttemptId = replacementAttemptId;
                    }
                },
                onWorkCompleted: (_, pixels) => Complete(request, requestEpoch, callbackAttemptId, pixels),
                onWorkFailed: (_, error) => RecordWorkFailure(request.CacheKey, requestEpoch, callbackAttemptId, error));
        }

        if (!accepted)
        {
            if (ownsReservation)
            {
                ReleaseInFlight(request.CacheKey, requestEpoch, attemptId);
            }
        }

        return accepted;
    }

    public void AdvanceScene()
    {
        lock (_gate)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            _sceneEpoch++;
            _resident.Clear();
            _failures.Clear();
            _inFlightEpochs.Clear();
            _inFlightAttemptIds.Clear();
            _completedAttemptIds.Clear();
            _inFlightCosts.Clear();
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
            _inFlightEpochs.Clear();
            _inFlightAttemptIds.Clear();
            _completedAttemptIds.Clear();
            _inFlightCosts.Clear();
            _usedBytes = 0;
            _activeCacheId = Guid.NewGuid();
            _evictionCount = 0;
            _lastResetAtUtc = DateTimeOffset.UtcNow;
        }

        _coordinator.CancelAll();
    }

    private void Complete(
        BackgroundTileRequest request,
        int requestEpoch,
        long attemptId,
        byte[] pixels)
    {
        try
        {
            var payload = new BackgroundTilePayload(request, pixels, ownsPixels: true);
            lock (_gate)
            {
                if (_disposed
                    || requestEpoch != _sceneEpoch
                    || !_inFlightAttemptIds.TryGetValue(request.CacheKey, out var currentAttemptId)
                    || currentAttemptId != attemptId)
                {
                    _staleCompletionCount++;
                    ReleaseInFlight(request.CacheKey, requestEpoch, attemptId);
                    return;
                }

                _inFlightEpochs.Remove(request.CacheKey);
                _inFlightAttemptIds.Remove(request.CacheKey);
                _inFlightCosts.Remove(request.CacheKey);
                _failures.Remove(request.CacheKey);
                _resident[request.CacheKey] = new CacheEntry(payload);
                _completedAttemptIds[request.CacheKey] = attemptId;
            }

        }
        catch (Exception error)
        {
            RecordWorkFailure(request.CacheKey, requestEpoch, attemptId, error);
        }
    }

    private void NotifyCompleted(
        BackgroundTileRequest request,
        int requestEpoch,
        long attemptId,
        Action<BackgroundTilePayload>? onCompleted)
    {
        if (onCompleted is null)
        {
            return;
        }

        BackgroundTilePayload? payload = null;
        lock (_gate)
        {
            if (!_disposed
                && requestEpoch == _sceneEpoch
                && _completedAttemptIds.TryGetValue(request.CacheKey, out var completedAttemptId)
                && completedAttemptId == attemptId
                && _resident.TryGetValue(request.CacheKey, out var entry))
            {
                payload = entry.Payload;
            }
        }

        if (payload is not null)
        {
            onCompleted(payload);
        }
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

    private void RecordWorkFailure(
        BackgroundTileCacheKey key,
        int requestEpoch,
        long attemptId,
        Exception error)
    {
        lock (_gate)
        {
            if (error is OperationCanceledException) _cancellationCount++;
            if (!_inFlightEpochs.TryGetValue(key, out var epoch) || epoch != requestEpoch ||
                !_inFlightAttemptIds.TryGetValue(key, out var current) || current != attemptId)
                return;

            if (error is not OperationCanceledException)
            {
                _failures.TryGetValue(key, out var previous);
                _failures[key] = (previous.Count + 1, _clock.GetTimestamp());
            }
            ReleaseInFlight(key, requestEpoch, attemptId);
        }
    }

    private void ReleaseInFlight(BackgroundTileCacheKey key, int requestEpoch, long attemptId)
    {
        lock (_gate)
        {
            if (_inFlightEpochs.TryGetValue(key, out var currentEpoch)
                && currentEpoch == requestEpoch
                && _inFlightAttemptIds.TryGetValue(key, out var currentAttemptId)
                && currentAttemptId == attemptId
                && _inFlightEpochs.Remove(key))
            {
                _inFlightAttemptIds.Remove(key);
                _usedBytes -= _inFlightCosts[key];
                _inFlightCosts.Remove(key);
            }
        }
    }

    private void EvictForAdmission(long byteCost, BackgroundTileCacheKey requestedKey)
    {
        while (_usedBytes + byteCost > _maxBytes)
        {
            var candidate = _resident.FirstOrDefault(pair =>
                !pair.Key.Equals(requestedKey) && !_pinnedKeys.Contains(pair.Key));
            if (candidate.Value is null)
            {
                return;
            }

            _resident.Remove(candidate.Key);
            _completedAttemptIds.Remove(candidate.Key);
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
            var reservationCount = _resident.Count + _inFlightEpochs.Count;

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
                _inFlightEpochs.Count,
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
            var reservationCount = _resident.Count + _inFlightEpochs.Count;
            return $"Cache {_usedBytes / (double)gibibyte:F2} GiB/{_maxBytes / (double)gibibyte:F2} GiB  |  "
                + $"{_resident.Count:N0} tiles  |  {reservationCount:N0} variants  |  {_evictionCount:N0} evictions";
        }
    }

    private sealed record CacheEntry(BackgroundTilePayload Payload);
}
