using System.Windows;
using System.Windows.Media;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.App;

// Each key is a downweb station. Its entire crossweb set replaces the previous set.
internal sealed class SlitOverlay : FrameworkElement
{
    private readonly SortedList<double, double[]> _reports = new();
    private static readonly Pen SlitPen = CreatePen();
    private SpatialBounds _viewport;
    private double _materialEnd;

    private static Pen CreatePen()
    {
        var pen = new Pen(Brushes.DeepSkyBlue, 2);
        pen.Freeze();
        return pen;
    }

    public void SetViewport(SpatialBounds viewport)
    {
        if (_viewport == viewport) return;
        _viewport = viewport;
        InvalidateVisual();
    }

    public void ExtendTo(double downweb)
    {
        _materialEnd = downweb;
        InvalidateVisual();
    }

    public void SetReport(double downweb, IEnumerable<double> crossweb)
    {
        _reports[downweb] = crossweb.ToArray();
        InvalidateVisual();
    }

    public void LoadDemoReports(SpatialBounds material, double reportSpacing)
    {
        _reports.Clear();
        _materialEnd = material.Bottom;
        var random = new Random(17);
        for (var dw = material.Y; dw < material.Bottom; dw += reportSpacing)
        {
            SetReport(dw, Enumerable.Range(1, 3).Select(lane =>
                material.X + material.Width * (lane / 4.0 + (random.NextDouble() - 0.5) * 0.018)));
        }
        InvalidateVisual();
    }

    public void AppendLiveReport(SpatialBounds material, double downweb, int seed, int row)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(row);
        var random = new Random(unchecked(seed + row));
        SetReport(downweb, Enumerable.Range(1, 3).Select(lane =>
            material.X + material.Width * (lane / 4.0 + (random.NextDouble() - 0.5) * 0.018)));
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_reports.Count == 0 || _viewport.Width <= 0 || _viewport.Height <= 0) return;
        // Include the last report before the viewport: it may still be active at the top.
        var low = 0;
        var high = _reports.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (_reports.Keys[mid] <= _viewport.Y) low = mid + 1;
            else high = mid;
        }

        var sx = ActualWidth / _viewport.Width;
        var sy = ActualHeight / _viewport.Height;
        for (var i = Math.Max(0, low - 1); i < _reports.Count; i++)
        {
            var start = Math.Max(_reports.Keys[i], _viewport.Y);
            if (start >= _viewport.Bottom) break;
            var next = i + 1 < _reports.Count ? _reports.Keys[i + 1] : _materialEnd;
            var end = Math.Min(next, _viewport.Bottom);
            if (end <= start) continue;
            foreach (var cw in _reports.Values[i])
            {
                if (cw < _viewport.X || cw > _viewport.Right) continue;
                var x = (cw - _viewport.X) * sx;
                drawing.DrawLine(SlitPen, new Point(x, (start - _viewport.Y) * sy),
                    new Point(x, (end - _viewport.Y) * sy));
            }
        }
    }
}
