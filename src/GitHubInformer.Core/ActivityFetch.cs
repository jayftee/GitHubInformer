namespace GitHubInformer.Core;

/// <summary>
/// What a Watched Repo's Activity fetch needs to know: the retention start, the repo's current signals and the Activity already stored.
/// </summary>
/// <param name="Since">The retention start: paging stops at the first item updated before it, and items closed before it are left out.</param>
/// <param name="Current">The repo's current signals, just fetched; Alert Families Not enabled there are skipped.</param>
public sealed record ActivityFetch(DateTimeOffset Since, RepoSignals Current)
{
    /// <summary>Gets the repo's Activity already stored, so details GitHub only gives one item at a time (who merged a PR) are fetched once.</summary>
    public IReadOnlyList<Activity> Known { get; init; } = [];

    /// <summary>Finds who closed an item, as already stored.</summary>
    /// <param name="signal">The item's Signal.</param>
    /// <param name="number">The item's number.</param>
    /// <param name="closedAt">When GitHub says it closed; a stored Activity that closed at another time (closed again) doesn't count.</param>
    /// <returns>The stored actor, or <see langword="null"/> when the item isn't stored, closed at another time or has no actor.</returns>
    public string? KnownActor(Signal signal, int number, DateTimeOffset closedAt) =>
        Known.FirstOrDefault(a => a.Signal == signal && a.Number == number && a.ClosedAt == closedAt)?.Actor;
}
