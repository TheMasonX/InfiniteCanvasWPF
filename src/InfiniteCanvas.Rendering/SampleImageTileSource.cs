namespace InfiniteCanvas.Rendering;

/// <summary>
/// Adapts generated sample tiles to the source-neutral background material contract.
/// </summary>
public sealed class SampleImageTileSource : IBackgroundTileSource
{
    private readonly Lock _gate = new();
    private Dictionary<string, SampleImageTile> _tiles =
        new Dictionary<string, SampleImageTile>(StringComparer.Ordinal);

    public void SetTiles(IEnumerable<SampleImageTile> tiles)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        var snapshot = tiles.ToDictionary(tile => tile.Id, StringComparer.Ordinal);
        lock (_gate)
        {
            _tiles = snapshot;
        }
    }

    public void AppendTiles(IEnumerable<SampleImageTile> tiles)
    {
        lock (_gate)
        {
            foreach (var tile in tiles) _tiles.Add(tile.Id, tile);
        }
    }

    public void RemoveTiles(IEnumerable<SampleImageTile> tiles)
    {
        lock (_gate)
        {
            foreach (var tile in tiles) _tiles.Remove(tile.Id);
        }
    }

    public ValueTask<BackgroundTilePayload> ResolveAsync(
        BackgroundTileRequest request,
        CancellationToken cancellationToken = default)
    {
        SampleImageTile tile;
        lock (_gate)
        {
            if (!_tiles.TryGetValue(request.Descriptor.TileId, out tile!))
            {
                throw new KeyNotFoundException($"Sample tile '{request.Descriptor.TileId}' was not found.");
            }
        }

        return tile.ResolveBackgroundTileAsync(request, cancellationToken);
    }
}