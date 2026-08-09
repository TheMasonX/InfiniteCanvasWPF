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

    private static SampleAnnotation CreateAnnotation(string id, double severity)
    {
        return new SampleAnnotation(
            id,
            "tile-1",
            id,
            new SpatialBounds(0, 0, 10, 10),
            new Bgra32Color(255, 0, 0, 255),
            "Crack",
            () => new Dictionary<string, object>(),
            defectPixelWidth: 1,
            defectPixelHeight: 1,
            defectPixels: [0],
            metrics: new AnnotationMetrics(0.9, severity));
    }
}