using InfiniteCanvas.Core;

namespace InfiniteCanvas.Tests;

[TestFixture]
public class RenderRequestTrackerTests
{
    [Test]
    public void SequenceContinuesBeyondInt32Range()
    {
        var tracker = new RenderRequestTracker();
        typeof(RenderRequestTracker).GetField("_currentVersion",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .SetValue(tracker, (long)int.MaxValue);
        var next = tracker.BeginRequest();
        Assert.That(next, Is.EqualTo((long)int.MaxValue + 1));
        Assert.That(tracker.IsCurrent(next), Is.True);
    }
    [Test]
    public void BeginRequest_ReturnsMonotonicVersions()
    {
        var tracker = new RenderRequestTracker();

        var first = tracker.BeginRequest();
        var second = tracker.BeginRequest();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(first, Is.LessThan(second));
            Assert.That(tracker.IsCurrent(second), Is.True);
            Assert.That(tracker.IsCurrent(first), Is.False);
        }
    }

    [Test]
    public void Advance_InvalidatesOlderPendingRenderRequests()
    {
        var tracker = new RenderRequestTracker();
        var requestVersion = tracker.BeginRequest();

        tracker.Advance();

        using (Assert.EnterMultipleScope())
        {
            Assert.That(tracker.CurrentVersion, Is.GreaterThan(requestVersion));
            Assert.That(tracker.IsCurrent(requestVersion), Is.False);
        }
    }
}
