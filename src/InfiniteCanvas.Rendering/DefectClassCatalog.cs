namespace InfiniteCanvas.Rendering;

public enum DefectSeverity
{
    Low,
    Medium,
    High,
    Critical
}

public sealed record DefectClassDefinition(
    string Name,
    DefectSeverity Severity,
    double FrequencyPercent,
    Bgra32Color Color);

public static class DefectClassCatalog
{
    public const double TotalFrequencyPercent = 100.0;

    public static IReadOnlyList<DefectClassDefinition> Definitions { get; } =
    [
        new("Stains / Patches", DefectSeverity.Low, 25.0, new(68, 119, 170, 255)),
        new("Scratches", DefectSeverity.Low, 20.0, new(34, 136, 51, 255)),
        new("Rust / Oxidation", DefectSeverity.Low, 15.0, new(204, 187, 68, 255)),
        new("Dents", DefectSeverity.Medium, 10.0, new(238, 102, 119, 255)),
        new("Roll Marks", DefectSeverity.Medium, 7.0, new(102, 204, 238, 255)),
        new("Rolled-in Scale", DefectSeverity.High, 5.0, new(170, 51, 119, 255)),
        new("Porosity", DefectSeverity.Medium, 4.0, new(117, 117, 117, 255)),
        new("Inclusions", DefectSeverity.High, 3.0, new(0, 119, 136, 255)),
        new("Stretcher Strains", DefectSeverity.Medium, 3.0, new(221, 85, 68, 255)),
        new("Blisters", DefectSeverity.High, 2.0, new(68, 170, 153, 255)),
        new("Orange Peel", DefectSeverity.Low, 2.0, new(238, 153, 0, 255)),
        new("Slivers", DefectSeverity.High, 1.0, new(102, 68, 170, 255)),
        new("Scabs", DefectSeverity.High, 1.0, new(136, 34, 85, 255)),
        new("Cracks", DefectSeverity.Critical, 1.0, new(187, 34, 34, 255)),
        new("Laps", DefectSeverity.Critical, 0.5, new(0, 102, 68, 255)),
        new("Seams", DefectSeverity.Critical, 0.5, new(85, 85, 0, 255))
    ];

    public static DefectClassDefinition Select(ref SampleImageGenerator.DeterministicRandom random)
    {
        var sample = random.NextDouble() * TotalFrequencyPercent;
        var cumulative = 0.0;
        foreach (var definition in Definitions)
        {
            cumulative += definition.FrequencyPercent;
            if (sample < cumulative)
            {
                return definition;
            }
        }

        return Definitions[^1];
    }
}