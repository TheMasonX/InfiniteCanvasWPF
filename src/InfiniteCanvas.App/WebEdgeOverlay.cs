using System.Windows;
using System.Windows.Media;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.App;

internal enum EdgeStatus { Found, Missing }
internal readonly record struct EdgePoint(double Crossweb, EdgeStatus Status = EdgeStatus.Found);
internal readonly record struct EdgeReport(double Downweb, EdgePoint Left, EdgePoint Right);

internal sealed class WebEdgeOverlay : FrameworkElement
{
    private List<EdgeReport> _reports = [];
    private SpatialBounds _material;
    private SpatialBounds _viewport;
    private static readonly Pen EdgePen = new(Brushes.Gold, 1.5);

    public Brush? OffwebBrush { get; set; } = new SolidColorBrush(Color.FromRgb(60, 60, 60));
    public bool ShowMissing { get; set; } = true;

    public void SetReports(SpatialBounds material, IEnumerable<EdgeReport> reports)
    {
        _reports = reports.OrderBy(r => r.Downweb).ToList();
        _material = material;
        InvalidateVisual();
    }

    public void AppendReport(SpatialBounds material, EdgeReport report)
    {
        _material = material;
        _reports.Add(report);
        InvalidateVisual();
    }

    public void SetViewport(SpatialBounds viewport)
    {
        if (_viewport == viewport) return;
        _viewport = viewport;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_reports.Count == 0 || _viewport.Width <= 0 || _viewport.Height <= 0) return;
        var start = _reports.BinarySearch(new EdgeReport(_viewport.Y, default, default),
            Comparer<EdgeReport>.Create((a, b) => a.Downweb.CompareTo(b.Downweb)));
        start = Math.Max(0, (start < 0 ? ~start : start) - 1);
        if (_reports[start].Downweb > _viewport.Bottom || _reports[^1].Downweb < _viewport.Y) return;
        var end = start;
        while (end < _reports.Count - 1 && _reports[end].Downweb < _viewport.Bottom) end++;

        DrawSide(true);
        DrawSide(false);

        void DrawSide(bool left)
        {
            double X(double cw) => (cw - _viewport.X) * ActualWidth / _viewport.Width;
            EdgePoint Edge(int i) => left ? _reports[i].Left : _reports[i].Right;
            Point Position(int i) => new(X(Edge(i).Crossweb),
                (_reports[i].Downweb - _viewport.Y) * ActualHeight / _viewport.Height);

            var sideX = X(left ? _material.X : _material.Right);
            var path = new StreamGeometry();
            using (var context = path.Open())
            {
                context.BeginFigure(new Point(sideX, Position(start).Y), true, false);
                context.LineTo(Position(start), false, false);
                for (var i = start + 1; i <= end; i++)
                    context.LineTo(Position(i), true, false);
                context.LineTo(new Point(sideX, Position(end).Y), false, false);
            }
            path.Freeze();
            drawing.DrawGeometry(OffwebBrush, EdgePen, path);
            if (!ShowMissing) return;
            for (var i = start; i <= end; i++)
            {
                if (Edge(i).Status != EdgeStatus.Missing) continue;
                var p = Position(i);
                drawing.DrawRectangle(Brushes.Magenta, null, new Rect(p.X - 3, p.Y - 3, 6, 6));
            }
        }
    }

    public static IEnumerable<EdgeReport> DemoReports(SpatialBounds material, double spacing)
    {
        var count = Math.Max(1, (int)Math.Ceiling(material.Height / spacing));
        for (var i = 0; i <= count; i++)
            yield return DemoReport(material, i, material.Y + material.Height * ((double)i / count));
    }

    public static EdgeReport DemoReport(SpatialBounds material, int i, double downweb)
    {
        EdgePoint Sample(double phase, bool lost, double baseline)
        {
            var drift = 0.018 * Math.Sin(i * 0.17 + phase) + 0.009 * Math.Sin(i * 0.41 + phase);
            return new(material.X + material.Width * (baseline + drift + (lost ? 0.035 : 0)),
                lost ? EdgeStatus.Missing : EdgeStatus.Found);
        }
        return new(downweb,
            Sample(0, i % 43 == 3, 0.08), Sample(2, i % 59 == 7, 0.92));
    }
}
