namespace InfiniteCanvas.Core;

public sealed class RenderRequestTracker
{
    private long _currentVersion;

    public long CurrentVersion => Volatile.Read(ref _currentVersion);

    public long BeginRequest()
    {
        return Interlocked.Increment(ref _currentVersion);
    }

    public void Advance()
    {
        Interlocked.Increment(ref _currentVersion);
    }

    public bool IsCurrent(long version)
    {
        return Volatile.Read(ref _currentVersion) == version;
    }
}
