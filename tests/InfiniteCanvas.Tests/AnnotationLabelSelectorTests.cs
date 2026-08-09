using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.Tests;

[TestFixture]
public sealed class AnnotationLabelSelectorTests
{
    [Test]
    public void SelectTopPriority_UsesSeverityThenIdAndRetainsSelectedItem()
    {
        var visibleItems = new ICanvasItem[]
        {
            CreateAnnotation("A-3", 0.90),
            CreateAnnotation("A-2", 0.90),
            CreateAnnotation("A-4", 0.60),
            CreateAnnotation("A-1", 0.10)
        };

        var selected = AnnotationLabelSelector.SelectTopPriority(
            visibleItems,
            maxLabels: 2,
            selectedAnnotationId: "A-1");

        using (Assert.EnterMultipleScope())
        {
            Assert.That(selected, Has.Count.EqualTo(3));
            Assert.That(selected.Select(item => ((SampleAnnotation)item).Id),
                Is.EqualTo(new[] { "A-2", "A-3", "A-1" }));
        }
    }

    [Test]
    public void SelectTopPriority_DoesNotAddSelectedItemWhenAlreadyInTopN()
    {
        var visibleItems = new ICanvasItem[]
        {
            CreateAnnotation("A-1", 0.10),
            CreateAnnotation("A-2", 0.90)
        };

        var selected = AnnotationLabelSelector.SelectTopPriority(
            visibleItems,
            maxLabels: 2,
            selectedAnnotationId: "A-2");

        Assert.That(selected.Select(item => ((SampleAnnotation)item).Id),
            Is.EqualTo(new[] { "A-2", "A-1" }));
    }

    [Test]
    public void SelectTopPriority_UsesProviderSeverityTimesAreaPriority()
    {
        var visibleItems = new ICanvasItem[]
        {
            CreateAnnotation("small-high", 0.90, new SpatialBounds(0, 0, 1, 1)),
            CreateAnnotation("large-low", 0.50, new SpatialBounds(0, 0, 4, 4))
        };

        var selected = AnnotationLabelSelector.SelectTopPriority(
            visibleItems,
            maxLabels: 1,
            selectedAnnotationId: null,
            SampleAnnotationLabelProvider.Default);

        Assert.That(((SampleAnnotation)selected.Single()).Id, Is.EqualTo("large-low"));
    }

    [Test]
    public void SampleProvider_FormatsAllLabelDisplays()
    {
        var annotation = CreateAnnotation(
            "annotation-1",
            0.90,
            new SpatialBounds(12.5, 34.75, 10, 10),
            tileId: "tile-7",
            classification: "Scratch");
        var provider = SampleAnnotationLabelProvider.Default;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.Class), Is.EqualTo("Scratch"));
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.Symbol), Is.EqualTo("S"));
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.TileId), Is.EqualTo("tile-7"));
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.Left), Is.EqualTo("12.5"));
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.Top), Is.EqualTo("34.75"));
            Assert.That(provider.GetLabelText(annotation, AnnotationLabelDisplay.LeftTop), Is.EqualTo("12.5, 34.75"));
        }
    }

    [Test]
    public void SampleProviderSet_ExposesAllHostLabelModes()
    {
        var providers = SampleAnnotationLabelProviderSet.Default.AnnotationLabelProviders;

        Assert.That(providers.Select(provider => provider.DisplayName), Is.EqualTo(
            new[] { "Class", "Symbol", "Tile ID", "Left", "Top", "Left, Top" }));
    }

    private static SampleAnnotation CreateAnnotation(
        string id,
        double severity,
        SpatialBounds? bounds = null,
        string tileId = "tile-1",
        string classification = "Crack")
    {
        return new SampleAnnotation(
            id,
            tileId,
            id,
            bounds ?? new SpatialBounds(0, 0, 10, 10),
            new Bgra32Color(255, 0, 0, 255),
            classification,
            () => new Dictionary<string, object>(),
            defectPixelWidth: 1,
            defectPixelHeight: 1,
            defectPixels: [0],
            metrics: new AnnotationMetrics(0.9, severity));
    }
}