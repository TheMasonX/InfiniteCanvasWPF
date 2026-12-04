namespace InfiniteCanvas.Rendering;

/// <summary>Combines tile demand from views that share one materializer, coordinator and byte budget.
/// Register, update and dispose views on the owning host thread. Use the registration as the
/// claimant for materializer requests. The host owns the shared services.</summary>
public sealed class ViewportInterestRegistry(TileWorkCoordinator coordinator, BackgroundTileMaterializer materializer)
{
    private readonly int _thread = Environment.CurrentManagedThreadId;
    private readonly Dictionary<View, ViewportInterestSet> _views = new();

    public View Register()
    {
        VerifyThread();
        var view = new View(this);
        _views.Add(view, ViewportInterestSet.Empty);
        return view;
    }

    private void VerifyThread()
    {
        if (Environment.CurrentManagedThreadId != _thread)
            throw new InvalidOperationException("Update viewport registrations on the owning host thread.");
    }

    private void Update(View view, ViewportInterestSet? next)
    {
        VerifyThread();
        if (!_views.TryGetValue(view, out var previous))
        {
            if (next.HasValue) throw new ObjectDisposedException(nameof(View));
            return;
        }

        if (next is { } interest)
        {
            if (!interest.IsInitialized) throw new ArgumentException("Use ViewportInterestSet.Empty to hide a pane.", nameof(next));
            _views[view] = interest;
        }
        else _views.Remove(view);

        var visible = new HashSet<BackgroundTileCacheKey>();
        var prefetch = new HashSet<BackgroundTileCacheKey>();
        var priorities = new Dictionary<BackgroundTileCacheKey, TileWorkPriority>();
        foreach (var pane in _views.Values)
        {
            visible.UnionWith(pane.VisibleKeys);
            prefetch.UnionWith(pane.PrefetchKeys);
            foreach (var key in pane.VisibleKeys) AddPriority(key, 0, pane);
            foreach (var key in pane.PrefetchKeys) AddPriority(key, 1, pane);
        }

        var combined = new ViewportInterestSet(visible, prefetch) { Priorities = priorities };
        materializer.SetPinnedKeys(visible);
        coordinator.PublishInterestSet(combined);
        if (next is null) coordinator.RemoveAllClaimants(view);
        else
        {
            foreach (var key in previous.VisibleKeys.Concat(previous.PrefetchKeys))
                if (!next.Value.Contains(key)) coordinator.RemoveClaimant(key, view);
        }

        void AddPriority(BackgroundTileCacheKey key, int rank, ViewportInterestSet pane)
        {
            var priority = new TileWorkPriority(rank, pane.SquaredDistanceFromCenter?.Invoke(key) ?? 0,
                Math.Abs((pane.SelectedMipLevel ?? key.MipLevel) - key.MipLevel), 0);
            if (!priorities.TryGetValue(key, out var other) || priority.CompareTo(other) < 0)
                priorities[key] = priority;
        }
    }

    public sealed class View : IDisposable
    {
        private readonly ViewportInterestRegistry _owner;
        internal View(ViewportInterestRegistry owner) => _owner = owner;
        public bool Contains(BackgroundTileCacheKey key)
        {
            _owner.VerifyThread();
            return _owner._views.TryGetValue(this, out var interest) && interest.Contains(key);
        }
        public void Publish(ViewportInterestSet interest) => _owner.Update(this, interest);
        public void Dispose() => _owner.Update(this, null);
    }
}
