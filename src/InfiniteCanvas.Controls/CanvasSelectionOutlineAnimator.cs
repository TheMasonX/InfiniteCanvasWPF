using System.Windows;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace InfiniteCanvas.Controls;

internal interface ICanvasSelectionOutlineAnimator
{
    void Apply(Shape outline);

    void Clear(Shape outline);
}

internal sealed class MarchingDashCanvasSelectionOutlineAnimator : ICanvasSelectionOutlineAnimator
{
    public void Apply(Shape outline)
    {
        outline.StrokeDashArray = [4, 3];
        var animation = new DoubleAnimation(0, -14, TimeSpan.FromMilliseconds(420))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        outline.BeginAnimation(Shape.StrokeDashOffsetProperty, animation);
    }

    public void Clear(Shape outline)
    {
        outline.BeginAnimation(Shape.StrokeDashOffsetProperty, null);
        outline.StrokeDashArray = null;
    }
}
