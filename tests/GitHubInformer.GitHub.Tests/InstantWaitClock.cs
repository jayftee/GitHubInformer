namespace GitHubInformer.GitHub.Tests;

/// <summary>
/// A clock fixed at one instant whose waits complete at once, recording how long each one asked for.
/// </summary>
internal sealed class InstantWaitClock : TimeProvider
{
    private readonly DateTimeOffset _now;

    /// <summary>Initializes a new instance of the <see cref="InstantWaitClock"/> class.</summary>
    /// <param name="now">The fixed current time.</param>
    public InstantWaitClock(DateTimeOffset now)
    {
        _now = now;
    }

    /// <summary>Gets the waits requested, in order.</summary>
    public List<TimeSpan> Waits { get; } = [];

    /// <inheritdoc />
    public override DateTimeOffset GetUtcNow() => _now;

    /// <inheritdoc />
    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        if (dueTime != Timeout.InfiniteTimeSpan)
        {
            Waits.Add(dueTime);
            dueTime = TimeSpan.Zero;
        }

        return System.CreateTimer(callback, state, dueTime, period);
    }
}
