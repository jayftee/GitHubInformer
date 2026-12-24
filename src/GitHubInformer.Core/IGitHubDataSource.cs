namespace GitHubInformer.Core;

/// <summary>
/// The source of the current state of a Watched Repo on GitHub. Only the Collector uses it.
/// </summary>
public interface IGitHubDataSource
{
    /// <summary>Gets the <c>X-RateLimit-Remaining</c> value GitHub sent on the last response, or <see langword="null"/> if unknown.</summary>
    int? RateLimitRemaining => null;

    /// <summary>Fetches the current signals for one Watched Repo.</summary>
    /// <param name="repo">The Watched Repo.</param>
    /// <param name="cancellationToken">Cancels the fetch.</param>
    /// <returns>The repo's current signals; Alert Families GitHub reports as disabled or not set up are listed in <see cref="RepoSignals.NotEnabledFamilies"/>.</returns>
    /// <exception cref="HttpRequestException">The repo's Harvest failed: a missing permission, a repo the PAT can't see, rate-limit exhaustion or another error response.</exception>
    Task<RepoSignals> FetchSignalsAsync(WatchedRepo repo, CancellationToken cancellationToken);

    /// <summary>
    /// Fetches the items that closed on one Watched Repo since the retention start, as Activity: newest-updated first, paging
    /// stops at the first item updated before <see cref="ActivityFetch.Since"/>. Alert Families Not enabled in
    /// <see cref="ActivityFetch.Current"/> are skipped.
    /// </summary>
    /// <param name="repo">The Watched Repo.</param>
    /// <param name="fetch">The retention start, the repo's current signals and its Activity already stored.</param>
    /// <param name="cancellationToken">Cancels the fetch.</param>
    /// <returns>The Activity, in no particular order; pull requests carry their author, not yet their PR group.</returns>
    /// <exception cref="HttpRequestException">The repo's Harvest failed.</exception>
    Task<IReadOnlyList<Activity>> FetchActivityAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken);
}
