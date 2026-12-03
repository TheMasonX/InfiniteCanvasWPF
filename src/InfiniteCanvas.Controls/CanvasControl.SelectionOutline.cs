using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace InfiniteCanvas.Controls;

public enum SelectionOutlineShape { Box, Ellipse }

public partial class CanvasControl
{
    public static readonly DependencyProperty SelectionThicknessProperty = DependencyProperty.Register(
        nameof(SelectionThickness), typeof(double), typeof(CanvasControl), new PropertyMetadata(4d, SelectionStyleChanged),
        value => value is double n && double.IsFinite(n) && n > 0);
    public static readonly DependencyProperty SelectionColorProperty = DependencyProperty.Register(
        nameof(SelectionColor), typeof(Brush), typeof(CanvasControl), new PropertyMetadata(Brushes.Red, SelectionStyleChanged));
    public static readonly DependencyProperty SelectionShapeProperty = DependencyProperty.Register(
        nameof(SelectionShape), typeof(SelectionOutlineShape), typeof(CanvasControl),
        new PropertyMetadata(SelectionOutlineShape.Box, SelectionStyleChanged));
    public static readonly DependencyProperty AnimateSelectionProperty = DependencyProperty.Register(
        nameof(AnimateSelection), typeof(bool), typeof(CanvasControl), new PropertyMetadata(true, SelectionStyleChanged));

    public double SelectionThickness { get => (double)GetValue(SelectionThicknessProperty); set => SetValue(SelectionThicknessProperty, value); }
    public Brush SelectionColor { get => (Brush)GetValue(SelectionColorProperty); set => SetValue(SelectionColorProperty, value); }
    public SelectionOutlineShape SelectionShape { get => (SelectionOutlineShape)GetValue(SelectionShapeProperty); set => SetValue(SelectionShapeProperty, value); }
    public bool AnimateSelection { get => (bool)GetValue(AnimateSelectionProperty); set => SetValue(AnimateSelectionProperty, value); }

    private static void SelectionStyleChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e) =>
        ((CanvasControl)sender).UpdateSelectionOutline();

    private void UpdateSelectionOutline()
    {
        if (SelectionLayer is null) return;
        var outline = SelectionLayer.Children.Count == 0 ? null : (Shape)SelectionLayer.Children[0];
        var ellipse = SelectionShape == SelectionOutlineShape.Ellipse;
        if (outline != null && (SelectedItem == null || (outline is Ellipse) != ellipse))
        {
            outline.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            SelectionLayer.Children.Clear();
            outline = null;
        }
        if (SelectedItem is not { } item || _regionViewport.Width <= 0 || _regionViewport.Height <= 0) return;
        if (outline == null)
        {
            outline = ellipse ? new Ellipse() : new Rectangle();
            SelectionLayer.Children.Add(outline);
        }

        var a = ToScreen(item.Bounds.X, item.Bounds.Y);
        var b = ToScreen(item.Bounds.Right, item.Bounds.Bottom);
        var padding = SelectionThickness + 2;
        outline.Width = Math.Max(16, b.X - a.X) + 2 * padding;
        outline.Height = Math.Max(16, b.Y - a.Y) + 2 * padding;
        Canvas.SetLeft(outline, (a.X + b.X - outline.Width) / 2);
        Canvas.SetTop(outline, (a.Y + b.Y - outline.Height) / 2);
        outline.Stroke = SelectionColor;
        outline.StrokeThickness = SelectionThickness;
        if (AnimateSelection == outline.HasAnimatedProperties) return;
        if (AnimateSelection)
        {
            outline.StrokeDashArray = [4, 2];
            outline.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(0, -6,
                TimeSpan.FromMilliseconds(800)) { RepeatBehavior = RepeatBehavior.Forever });
        }
        else
        {
            outline.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
            outline.StrokeDashArray = null;
        }
    }
}
