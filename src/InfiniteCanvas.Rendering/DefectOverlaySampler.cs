namespace InfiniteCanvas.Rendering;

public static class DefectOverlaySampler
{
    public static byte ResolveDisplayValue(byte currentValue, SampleAnnotation annotation, double worldX, double worldY)
    {
        ArgumentNullException.ThrowIfNull(annotation);

        return annotation.TryGetDefectValue(worldX, worldY, out var defectValue)
            ? defectValue
            : currentValue;
    }

    public static byte ResolveDisplayValue(byte currentValue, IEnumerable<SampleAnnotation> annotations, double worldX, double worldY)
    {
        return SampleDefect(annotations, worldX, worldY) ?? currentValue;
    }

    public static byte? SampleDefect(IEnumerable<SampleAnnotation> annotations, double worldX, double worldY)
    {
        ArgumentNullException.ThrowIfNull(annotations);
        byte? value = null;
        foreach (var annotation in annotations)
        {
            ArgumentNullException.ThrowIfNull(annotation);
            if (annotation.TryGetDefectValue(worldX, worldY, out var pixel))
            {
                value = pixel;
            }
        }

        return value;
    }
}
