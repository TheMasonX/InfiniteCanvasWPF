using InfiniteCanvas.Core;

namespace InfiniteCanvas.Tests;

[TestFixture]
public class ViewportZoomPolicyTests
{
    [Test]
    public void ComputeWheelDeltas_ContinuesFreeAxisAfterOtherAxisClamps()
    {
        var deltas = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 1,
            minimumScaleX: 0.5,
            minimumScaleY: 0.25,
            requestedScaleDelta: 0.8);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deltas.ScaleX, Is.EqualTo(1));
            Assert.That(deltas.ScaleY, Is.EqualTo(0.8));
            Assert.That(deltas.HasChange, Is.True);
        }
    }

    [Test]
    public void ComputeWheelDeltas_ZoomInKeepsClampedAxisUntilUniformTargetIsLegal()
    {
        var deltas = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 0.4,
            minimumScaleX: 0.5,
            minimumScaleY: 0.25,
            requestedScaleDelta: 1.2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deltas.ScaleX, Is.EqualTo(1));
            Assert.That(deltas.ScaleY, Is.EqualTo(1.2));
        }
    }

    [Test]
    public void ComputeWheelDeltas_ZoomInRecoversUniformScaleWhenFreeAxisClearsFloor()
    {
        var deltas = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 0.48,
            minimumScaleX: 0.5,
            minimumScaleY: 0.25,
            requestedScaleDelta: 1.2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deltas.ScaleX, Is.EqualTo(1.152));
            Assert.That(deltas.ScaleY, Is.EqualTo(1.2));
        }
    }

    [Test]
    public void ComputeWheelDeltas_ZoomInRecoversUniformScaleFromYClamp()
    {
        var deltas = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.48,
            currentScaleY: 0.5,
            minimumScaleX: 0.25,
            minimumScaleY: 0.5,
            requestedScaleDelta: 1.2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deltas.ScaleX, Is.EqualTo(1.2));
            Assert.That(deltas.ScaleY, Is.EqualTo(1.152));
        }
    }

    [Test]
    public void ComputeDisplayPercent_UsesAxisWithLargestMinimumScale()
    {
        var percent = ViewportZoomPolicy.ComputeDisplayPercent(
            scaleX: 0.8,
            scaleY: 0.5,
            minimumScaleX: 0.4,
            minimumScaleY: 0.5);

        Assert.That(percent, Is.EqualTo(100));
    }

    [Test]
    public void ComputeWheelDeltas_BothAxesClamped_ChoosesMaxUniformTargetOrFallsBack()
    {
        // Case: both axes share the same floor.
        var deltas1 = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 0.5,
            minimumScaleX: 0.5,
            minimumScaleY: 0.5,
            requestedScaleDelta: 1.2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(deltas1.ScaleX, Is.EqualTo(1.2));
            Assert.That(deltas1.ScaleY, Is.EqualTo(1.2));
        }

        // Case: the higher floor stays fixed while the lower floor catches up.
        var deltas2 = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 0.5,
            minimumScaleX: 0.5,
            minimumScaleY: 0.7,
            requestedScaleDelta: 1.1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(Math.Round(deltas2.ScaleX, 3), Is.EqualTo(1.1));
            Assert.That(Math.Round(deltas2.ScaleY, 3), Is.EqualTo(1.4));
        }
    }

    [Test]
    public void ComputeWheelDeltas_BothAxesAtDifferentFloors_DoesNotJumpPastOneNotch()
    {
        var firstStep = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.5,
            currentScaleY: 0.7,
            minimumScaleX: 0.5,
            minimumScaleY: 0.7,
            requestedScaleDelta: 1.2);

        var recoveredStep = ViewportZoomPolicy.ComputeWheelDeltas(
            currentScaleX: 0.6,
            currentScaleY: 0.7,
            minimumScaleX: 0.5,
            minimumScaleY: 0.7,
            requestedScaleDelta: 1.2);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(firstStep.ScaleX, Is.EqualTo(1.2));
            Assert.That(firstStep.ScaleY, Is.EqualTo(1));
            Assert.That(recoveredStep.ScaleX, Is.EqualTo(1.2));
            Assert.That(recoveredStep.ScaleY, Is.EqualTo(0.6 / 0.7 * 1.2).Within(0.0000001));
        }
    }
}