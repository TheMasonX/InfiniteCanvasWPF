using System.Windows;
using System.Windows.Media;
using InfiniteCanvas.Controls;
using InfiniteCanvas.Core;
using InfiniteCanvas.Rendering;

namespace InfiniteCanvas.App;

internal sealed class TileGridOverlay : FrameworkElement
{
    private static readonly Pen GridPen = CreatePen();
    private SpatialBounds _viewport;
    private IReadOnlyList<SampleImageTile> _tiles = [];
    private (CanvasFrame Frame, IReadOnlyList<SampleImageTile> Tiles)? _prepared;

    public void Stage(CanvasFrame frame, IReadOnlyList<SampleImageTile> tiles) => _prepared = (frame, tiles);

    public void Discard(CanvasFrame frame)
    {
        if (ReferenceEquals(_prepared?.Frame, frame)) _prepared = null;
    }

    public void Commit(CanvasFrame frame)
    {
        if (_prepared is not { } pending || !ReferenceEquals(pending.Frame, frame)) return;
        _prepared = null;
        Update(frame.Viewport, pending.Tiles);
    }

    private void Update(SpatialBounds viewport, IReadOnlyList<SampleImageTile> tiles)
    {
        if (_viewport == viewport && _tiles.SequenceEqual(tiles)) return;
        _viewport = viewport;
        _tiles = tiles;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (_viewport.Width <= 0 || _viewport.Height <= 0) return;
        var scaleX = ActualWidth / _viewport.Width;
        var scaleY = ActualHeight / _viewport.Height;
        var columns = new HashSet<double>();
        var rows = new HashSet<double>();
        foreach (var tile in _tiles)
        {
            columns.Add(tile.Bounds.X);
            columns.Add(tile.Bounds.Right);
            rows.Add(tile.Bounds.Y);
            rows.Add(tile.Bounds.Bottom);
        }

        foreach (var column in columns)
        {
            var x = (column - _viewport.X) * scaleX;
            drawing.DrawLine(GridPen, new Point(x, 0), new Point(x, ActualHeight));
        }
        foreach (var row in rows)
        {
            var y = (row - _viewport.Y) * scaleY;
            drawing.DrawLine(GridPen, new Point(0, y), new Point(ActualWidth, y));
        }
    }

    private static Pen CreatePen()
    {
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(180, 40, 210, 190)), 1);
        pen.Freeze();
        return pen;
    }
}
