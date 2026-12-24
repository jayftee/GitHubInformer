namespace GitHubInformer.Core;

/// <summary>
/// Activity read from the store: every Activity closed since a time.
/// </summary>
/// <param name="Items">The Activity, newest first.</param>
public sealed record ActivityLog(IReadOnlyList<Activity> Items)
{
    /// <summary>Narrows the Activity to the repos a filter keeps.</summary>
    /// <param name="filter">The repo filter.</param>
    /// <returns>The Activity of the kept repos.</returns>
    public ActivityLog For(RepoFilter filter)
    {
        ArgumentNullException.ThrowIfNull(filter);
        return this with { Items = [.. Items.Where(a => filter.Includes(a.Repo))] };
    }
}
