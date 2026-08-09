using InfiniteCanvas.Core;

namespace InfiniteCanvas.Rendering;

public static class AnnotationLabelSelector
{
    public static IReadOnlyList<ICanvasItem> SelectTopPriority(
        IReadOnlyList<ICanvasItem> visibleItems,
        int maxLabels,
        string? selectedAnnotationId)
    {
        return SelectTopPriority(
            visibleItems,
            maxLabels,
            selectedAnnotationId,
            SampleAnnotationLabelProvider.Default);
    }

    public static IReadOnlyList<ICanvasItem> SelectTopPriority(
        IReadOnlyList<ICanvasItem> visibleItems,
        int maxLabels,
        string? selectedAnnotationId,
        ICanvasLabelProvider labelProvider)
    {
        ArgumentNullException.ThrowIfNull(visibleItems);
        ArgumentNullException.ThrowIfNull(labelProvider);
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
            if (!labelProvider.CanProvide(item))
            {
                continue;
            }

            if (item.Id == selectedAnnotationId)
            {
                selectedItem = item;
            }

            var priority = new AnnotationLabelPriority(labelProvider.GetPriority(item), item.Id);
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

        selected.Sort((left, right) => CompareBestFirst(left, right, labelProvider));
        return selected;
    }

    private static int CompareBestFirst(
        ICanvasItem left,
        ICanvasItem right,
        ICanvasLabelProvider labelProvider)
    {
        var priorityComparison = labelProvider.GetPriority(right)
            .CompareTo(labelProvider.GetPriority(left));
        return priorityComparison != 0
            ? priorityComparison
            : StringComparer.Ordinal.Compare(left.Id, right.Id);
    }

    private readonly record struct AnnotationLabelPriority(double Priority, string AnnotationId);

    private sealed class WorstFirstComparer : IComparer<AnnotationLabelPriority>
    {
        public static WorstFirstComparer Instance { get; } = new();

        public int Compare(AnnotationLabelPriority left, AnnotationLabelPriority right)
        {
            var priorityComparison = left.Priority.CompareTo(right.Priority);
            return priorityComparison != 0
                ? priorityComparison
                : StringComparer.Ordinal.Compare(right.AnnotationId, left.AnnotationId);
        }
    }
}