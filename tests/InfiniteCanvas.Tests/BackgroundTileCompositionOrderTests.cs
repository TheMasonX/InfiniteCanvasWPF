using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Tests;

[TestFixture]
public sealed class BackgroundTileCompositionOrderTests
{
    [Test]
    public void Order_UsesPriorityThenTileIdIndependentOfInputOrder()
    {
        var lowerPriority = CreateDescriptor("source", "z-tile", 1);
        var higherPriority = CreateDescriptor("source", "a-tile", 2);
        var higherTileId = CreateDescriptor("source", "z-tile", 2);

        var ordered = BackgroundTileCompositionOrder.Order(
            [higherTileId, lowerPriority, higherPriority]);

        Assert.That(ordered.Select(descriptor => descriptor.TileId), Is.EqualTo(
            ["z-tile", "a-tile", "z-tile"]));
    }

    [Test]
    public void Order_UsesSourceIdToSeparateEqualTileIdsAcrossSessions()
    {
        var sourceB = CreateDescriptor("source-b", "same-tile", 1);
        var sourceA = CreateDescriptor("source-a", "same-tile", 1);

        var ordered = BackgroundTileCompositionOrder.Order([sourceA, sourceB]);

        Assert.That(ordered.Select(descriptor => descriptor.SourceId), Is.EqualTo(
            ["source-a", "source-b"]));
    }

    [Test]
    public void Constructor_RejectsNonFinitePriority()
    {
        Assert.That(
            () => CreateDescriptor("source", "tile", double.NaN),
            Throws.TypeOf<ArgumentOutOfRangeException>());
    }

    private static BackgroundTileDescriptor CreateDescriptor(
        string sourceId,
        string tileId,
        double priority) => new(
            sourceId,
            tileId,
            1,
            new SpatialBounds(0, 0, 10, 10),
            10,
            10,
            priority: priority);
}