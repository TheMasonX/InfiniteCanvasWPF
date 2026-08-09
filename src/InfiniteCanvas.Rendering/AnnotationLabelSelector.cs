using InfiniteCanvas.Core;

namespace InfiniteCanvas.Rendering;

public static class AnnotationLabelSelector
{
    public static IReadOnlyList<ICanvasItem> SelectTopPriority(
        IReadOnlyList<ICanvasItem> visibleItems,
        int maxLabels,
        string? selectedAnnotationId)
    {
        ArgumentNullException.ThrowIfNull(visibleItems);
        if (maxLabels <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxLabels));
        }

        var queue = new PriorityQueue<ICanvasItem, AnnotationLabelPriority>(
            maxLabels,
            WorstFirstComparer.Instance);
        ICanvasItem? selectedItem = null;

        foreach (var item in visibleItems)
        {
            if (item is not SampleAnnotation annotation)
            {
                continue;
            }

            if (annotation.Id == selectedAnnotationId)
            {
                selectedItem = item;
            }

            var priority = new AnnotationLabelPriority(annotation.Metrics.Severity, annotation.Id);
            if (queue.Count < maxLabels)
            {
                queue.Enqueue(item, priority);
                continue;
            }

            queue.TryPeek(out _, out var worstPriority);
            if (WorstFirstComparer.Instance.Compare(priority, worstPriority) > 0)
            {
                queue.Dequeue();
                queue.Enqueue(item, priority);
            }
        }

        var selected = queue.UnorderedItems
            .Select(entry => entry.Element)
            .ToList();
        if (selectedItem is not null && !selected.Any(item => ReferenceEquals(item, selectedItem)))
        {
            selected.Add(selectedItem);
        }

        selected.Sort(CompareBestFirst);
        return selected;
    }

    private static int CompareBestFirst(ICanvasItem left, ICanvasItem right)
    {
        var leftAnnotation = (SampleAnnotation)left;
        var rightAnnotation = (SampleAnnotation)right;
        var severityComparison = rightAnnotation.Metrics.Severity.CompareTo(leftAnnotation.Metrics.Severity);
        return severityComparison != 0
            ? severityComparison
            : StringComparer.Ordinal.Compare(leftAnnotation.Id, rightAnnotation.Id);
    }

    private readonly record struct AnnotationLabelPriority(double Severity, string AnnotationId);

    private sealed class WorstFirstComparer : IComparer<AnnotationLabelPriority>
    {
        public static WorstFirstComparer Instance { get; } = new();

        public int Compare(AnnotationLabelPriority left, AnnotationLabelPriority right)
        {
            var severityComparison = left.Severity.CompareTo(right.Severity);
            return severityComparison != 0
                ? severityComparison
                : StringComparer.Ordinal.Compare(right.AnnotationId, left.AnnotationId);
        }
    }
}