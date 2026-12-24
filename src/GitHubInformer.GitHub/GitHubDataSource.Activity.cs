using System.Globalization;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>
/// The closed items of a Watched Repo, as Activity. Each Signal has its own fetch, listed in <see cref="FetchActivityAsync"/>.
/// </summary>
public sealed partial class GitHubDataSource
{
    /// <inheritdoc />
    public async Task<IReadOnlyList<Activity>> FetchActivityAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repo);
        ArgumentNullException.ThrowIfNull(fetch);
        var closed = new List<Activity>();
        closed.AddRange(await FetchClosedPrsAsync(repo, fetch, cancellationToken).ConfigureAwait(false));
        closed.AddRange(await FetchClosedDependabotAlertsAsync(repo, fetch, cancellationToken).ConfigureAwait(false));
        closed.AddRange(await FetchClosedCodeScanningAlertsAsync(repo, fetch, cancellationToken).ConfigureAwait(false));
        closed.AddRange(await FetchResolvedSecretsAsync(repo, fetch, cancellationToken).ConfigureAwait(false));

        // The lists are read down to the first item updated before the retention start; some updated since closed before it.
        var activity = new List<Activity>();
        foreach (var item in closed.Where(a => a.ClosedAt >= fetch.Since))
        {
            activity.Add(item.Outcome == ActivityOutcome.Merged ? await WithWhoMergedAsync(repo, fetch, item, cancellationToken).ConfigureAwait(false) : item);
        }

        return activity;
    }

    // Merged: merge time; Closed (not merged): close time. GitHub's list doesn't say who merged or closed a PR.
    private async Task<IEnumerable<Activity>> FetchClosedPrsAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        var pulls = await GetAllPagesAsync<PullRequestItem>(
            RepoUrl(repo, "pulls?state=closed&sort=updated&direction=desc&per_page=100"),
            cancellationToken,
            isTooOld: p => p.UpdatedAt < fetch.Since).ConfigureAwait(false) ?? [];
        return pulls.Select(pull => new Activity(
            repo,
            Signal.OpenPrs,
            pull.Number,
            pull.MergedAt is null ? ActivityOutcome.ClosedNotMerged : ActivityOutcome.Merged,
            pull.MergedAt ?? pull.ClosedAt ?? pull.UpdatedAt,
            pull.Title,
            pull.HtmlUrl,
            pull.CreatedAt)
        {
            Author = pull.User?.Login,
            AuthorIsBot = string.Equals(pull.User?.Type, "Bot", StringComparison.OrdinalIgnoreCase),
        });
    }

    // Who merged a PR: as already stored, or one request for a PR not stored yet.
    private async Task<Activity> WithWhoMergedAsync(WatchedRepo repo, ActivityFetch fetch, Activity merged, CancellationToken cancellationToken) =>
        merged with
        {
            Actor = fetch.KnownActor(Signal.OpenPrs, merged.Number, merged.ClosedAt)
                ?? (await GetAsync<PullRequestItem>(RepoUrl(repo, $"pulls/{merged.Number.ToString(CultureInfo.InvariantCulture)}"), cancellationToken).ConfigureAwait(false)).MergedBy?.Login,
        };
}
