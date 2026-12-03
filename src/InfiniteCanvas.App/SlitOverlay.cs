using System.Windows;
using System.Windows.Media;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.App;

// Each key is a downweb station. Its entire crossweb set replaces the previous set.
internal sealed class SlitOverlay(DemoMaterialReports reports) : FrameworkElement
{
    private SortedList<double, double[]> Reports => reports.Slits;
    private static readonly Pen SlitPen = CreatePen();
    private SpatialBounds _viewport;
    private long _revision = -1;


    private static Pen CreatePen()
    {
        var pen = new Pen(Brushes.DeepSkyBlue, 2);
        pen.Freeze();
        return pen;
    }

    public void SetViewport(SpatialBounds viewport)
    {
        if (_viewport == viewport && _revision == reports.Revision) return;
        _revision = reports.Revision;
        _viewport = viewport;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (Reports.Count == 0 || _viewport.Width <= 0 || _viewport.Height <= 0) return;
        // Include the last report before the viewport: it may still be active at the top.
        var low = 0;
        var high = Reports.Count;
        while (low < high)
        {
            var mid = low + (high - low) / 2;
            if (Reports.Keys[mid] <= _viewport.Y) low = mid + 1;
            else high = mid;
        }

        var sx = ActualWidth / _viewport.Width;
        var sy = ActualHeight / _viewport.Height;
        for (var i = Math.Max(0, low - 1); i < Reports.Count; i++)
        {
            var start = Math.Max(Reports.Keys[i], _viewport.Y);
            if (start >= _viewport.Bottom) break;
            var next = i + 1 < Reports.Count ? Reports.Keys[i + 1] : reports.Material.Bottom;
            var end = Math.Min(next, _viewport.Bottom);
            if (end <= start) continue;
            foreach (var cw in Reports.Values[i])
            {
                if (cw < _viewport.X || cw > _viewport.Right) continue;
                var x = (cw - _viewport.X) * sx;
                drawing.DrawLine(SlitPen, new Point(x, (start - _viewport.Y) * sy),
                    new Point(x, (end - _viewport.Y) * sy));
            }
        }
    }
}
