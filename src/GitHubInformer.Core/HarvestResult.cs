namespace GitHubInformer.Core;

/// <summary>
/// The outcome of one Harvest: the signals captured, or the error, for every Watched Repo and when.
/// </summary>
/// <param name="HarvestedAt">When the Harvest ran.</param>
/// <param name="Day">The calendar day, in the Collector's local time zone, whose Daily Counts the Harvest overwrites.</param>
/// <param name="Repos">The outcome per Watched Repo.</param>
public sealed record HarvestResult(DateTimeOffset HarvestedAt, DateOnly Day, IReadOnlyList<RepoHarvest> Repos)
{
    /// <summary>
    /// Gets a value indicating whether the Harvest succeeded: at least one Watched Repo was harvested.
    /// Only a successful Harvest moves the last-harvested time and purges old Daily Counts; one where every repo failed does neither.
    /// </summary>
    public bool Succeeded => Repos.Any(r => r.Succeeded);

    /// <summary>Gets the <c>X-RateLimit-Remaining</c> GitHub reported last during the Harvest, or <see langword="null"/> if unknown.</summary>
    public int? RateLimitRemaining { get; init; }
}
