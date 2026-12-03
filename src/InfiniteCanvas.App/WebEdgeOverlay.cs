using System.Windows;
using System.Windows.Media;
using InfiniteCanvas.Core;

namespace InfiniteCanvas.App;

internal enum EdgeStatus { Found, Missing }
internal readonly record struct EdgePoint(double Crossweb, EdgeStatus Status = EdgeStatus.Found);
internal readonly record struct EdgeReport(double Downweb, EdgePoint Left, EdgePoint Right);

internal sealed class WebEdgeOverlay(DemoMaterialReports reports) : FrameworkElement
{
    private List<EdgeReport> Reports => reports.Edges;
    private SpatialBounds _viewport;
    private long _revision = -1;
    private static readonly Pen EdgePen = new(Brushes.Gold, 1.5);

    internal static readonly Brush DefaultFill = new SolidColorBrush(Color.FromRgb(60, 60, 60));
    public Brush? OffwebBrush { get; set; } = DefaultFill;
    public bool ShowMissing { get; set; } = true;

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
        var start = Reports.BinarySearch(new EdgeReport(_viewport.Y, default, default),
            Comparer<EdgeReport>.Create((a, b) => a.Downweb.CompareTo(b.Downweb)));
        start = Math.Max(0, (start < 0 ? ~start : start) - 1);
        if (Reports[start].Downweb > _viewport.Bottom || Reports[^1].Downweb < _viewport.Y) return;
        var end = start;
        while (end < Reports.Count - 1 && Reports[end].Downweb < _viewport.Bottom) end++;

        DrawSide(true);
        DrawSide(false);

        void DrawSide(bool left)
        {
            double X(double cw) => (cw - _viewport.X) * ActualWidth / _viewport.Width;
            EdgePoint Edge(int i) => left ? Reports[i].Left : Reports[i].Right;
            Point Position(int i) => new(X(Edge(i).Crossweb),
                (Reports[i].Downweb - _viewport.Y) * ActualHeight / _viewport.Height);

            var sideX = X(left ? reports.Material.X : reports.Material.Right);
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

}
