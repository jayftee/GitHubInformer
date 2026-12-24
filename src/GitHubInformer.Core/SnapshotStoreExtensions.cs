namespace GitHubInformer.Core;

/// <summary>
/// Read-side helpers over an <see cref="ISnapshotStore"/>.
/// </summary>
public static class SnapshotStoreExtensions
{
    /// <summary>Reads the latest Snapshot and the Daily Counts, narrowed to the repos a filter keeps.</summary>
    /// <param name="store">The Snapshot store.</param>
    /// <param name="filter">The repo filter.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The filtered dashboard read model.</returns>
    public static async Task<DashboardView> ReadDashboardViewAsync(this ISnapshotStore store, RepoFilter filter, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(filter);
        var snapshot = await store.GetLatestSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var history = await store.GetDailyCountsAsync(cancellationToken).ConfigureAwait(false);
        return new DashboardView(filter, snapshot.For(filter), history.For(filter));
    }
}
