using System.Collections.Concurrent;
using GitHubInformer.Core;

namespace GitHubInformer.Collector.Tests;

/// <summary>
/// In-memory GitHub: each Watched Repo returns the Open PRs or the failure the test set, or hangs until the Harvest is cancelled.
/// </summary>
internal sealed class ScriptedGitHub : IGitHubDataSource
{
    private static readonly DateTimeOffset _openedAt = new(2026, 12, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly ConcurrentDictionary<string, int> _openPrCounts = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, string> _failures = new(StringComparer.OrdinalIgnoreCase);
    private int _calls;

    /// <inheritdoc />
    public int? RateLimitRemaining { get; set; }

    /// <summary>Gets or sets a value indicating whether every fetch waits until its Harvest is cancelled.</summary>
    public bool HangUntilCancelled { get; set; }

    /// <summary>Gets how many times a Watched Repo was fetched.</summary>
    public int Calls => Volatile.Read(ref _calls);

    /// <summary>Makes the given Watched Repo return this many Open PRs.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="count">The number of Open PRs.</param>
    public void SetOpenPrs(string repo, int count) => _openPrCounts[repo] = count;

    /// <summary>Makes the given Watched Repo fail with the given error.</summary>
    /// <param name="repo">The Watched Repo name.</param>
    /// <param name="error">The error message.</param>
    public void SetFailure(string repo, string error) => _failures[repo] = error;

    /// <inheritdoc />
    public async Task<RepoSignals> FetchSignalsAsync(WatchedRepo repo, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(repo);
        Interlocked.Increment(ref _calls);
        if (HangUntilCancelled)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
        }

        if (_failures.TryGetValue(repo.Name, out var error))
        {
            throw new HttpRequestException(error);
        }

        var openPrs = Enumerable.Range(1, _openPrCounts.GetValueOrDefault(repo.Name))
            .Select(n => new OpenPr(n, $"PR {n}", new Uri($"https://github.com/OrgRootName/{repo.Name}/pull/{n}"), _openedAt))
            .ToList();
        return new RepoSignals(openPrs);
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<Activity>> FetchActivityAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Activity>>([]);
}
