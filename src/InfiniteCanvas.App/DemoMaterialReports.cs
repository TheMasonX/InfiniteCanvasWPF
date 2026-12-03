using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.App;

// Both sides inspect the same physical web. Each pane projects these reports through its own camera.
internal sealed class DemoMaterialReports
{
    public SortedList<double, double[]> Slits { get; } = new();
    public List<EdgeReport> Edges { get; } = [];
    public SpatialBounds Material { get; private set; }
    public long Revision { get; private set; }

    public void ExtendTo(SpatialBounds material)
    {
        if (Material == material) return;
        Material = material;
        Revision++;
    }
    private DemoSimulationSettings _settings = new();
    public DemoSimulationSettings Settings => _settings;
    private int _seed;

    public void Reset(SpatialBounds material, GeneratorOptions options, DemoSimulationSettings settings)
    {
        Slits.Clear();
        Edges.Clear();
        Material = material;
        _settings = settings;
        _seed = options.Seed;
        Edges.Add(Edge(0, material.Y));
        var count = (int)Math.Ceiling(material.Height / options.PixelHeight);
        for (int row = 0; row < count; row++)
        {
            var y = material.Y + (double)row * options.PixelHeight;
            AppendRow(row, y, Math.Min(material.Bottom, y + options.PixelHeight));
        }
    }

    public void AppendRow(int row, double start, double end)
    {
        var random = new Random(unchecked(_seed + row));
        var positions = new double[_settings.SlitCount];
        for (int i = 0; i < positions.Length; i++)
        {
            var lane = (i + 1.0 + (random.NextDouble() - 0.5) * 0.072) / (positions.Length + 1);
            positions[i] = Material.X + Material.Width * lane;
        }
        Slits[start] = positions;
        Edges.Add(Edge(row + 1, end));
        Revision++;
    }

    private EdgeReport Edge(int row, double downweb)
    {
        var middle = (_settings.LeftEdgeFraction + _settings.RightEdgeFraction) / 2;
        EdgePoint Sample(double baseline, double phase, bool lost, double min, double max)
        {
            var drift = (2 * Math.Sin(row * 0.17 + phase) + Math.Sin(row * 0.41 + phase)) / 3;
            var fraction = Math.Clamp(baseline + _settings.EdgeWanderFraction * (drift + (lost ? 1.3 : 0)), min, max);
            return new(Material.X + Material.Width * fraction, lost ? EdgeStatus.Missing : EdgeStatus.Found);
        }
        return new(downweb, Sample(_settings.LeftEdgeFraction, 0, row % 43 == 3, 0, middle),
            Sample(_settings.RightEdgeFraction, 2, row % 59 == 7, middle, 1));
    }
}
