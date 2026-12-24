namespace GitHubInformer.Core;

/// <summary>
/// The Watched Repos a dashboard view is narrowed to: one, several, or all of them.
/// </summary>
public sealed class RepoFilter
{
    private readonly HashSet<string> _names;

    private RepoFilter(IReadOnlyList<WatchedRepo> selected)
    {
        Selected = selected;
        _names = new HashSet<string>(selected.Select(r => r.Name), StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>Gets the filter that keeps every Watched Repo.</summary>
    public static RepoFilter All { get; } = new([]);

    /// <summary>Gets a value indicating whether every Watched Repo is kept.</summary>
    public bool IsAll => Selected.Count == 0;

    /// <summary>Gets the selected Watched Repos in configuration order; empty when every Watched Repo is kept.</summary>
    public IReadOnlyList<WatchedRepo> Selected { get; }

    /// <summary>Gets a filter that keeps a single Watched Repo, e.g. for a link to that repo's detail.</summary>
    /// <param name="repo">The repo to keep.</param>
    /// <returns>The filter.</returns>
    public static RepoFilter Only(WatchedRepo repo)
    {
        ArgumentNullException.ThrowIfNull(repo);
        return new RepoFilter([repo]);
    }

    /// <summary>Reads a filter from the repo names in a URL.</summary>
    /// <param name="names">The <c>repos</c> values; <see langword="null"/> or empty means all.</param>
    /// <param name="watchedRepos">The configured Watched Repos. Names that are not Watched Repos are ignored.</param>
    /// <returns>The filter; <see cref="All"/> when no known repo, or every Watched Repo, is named.</returns>
    public static RepoFilter Parse(IEnumerable<string?>? names, IEnumerable<WatchedRepo> watchedRepos)
    {
        ArgumentNullException.ThrowIfNull(watchedRepos);
        var watched = watchedRepos.ToList();
        var requested = new HashSet<string>(names?.OfType<string>().Select(n => n.Trim()) ?? [], StringComparer.OrdinalIgnoreCase);
        var selected = watched.Where(r => requested.Contains(r.Name)).ToList();
        return selected.Count == 0 || selected.Count == watched.Count ? All : new RepoFilter(selected);
    }

    /// <summary>Tells whether a repo is kept.</summary>
    /// <param name="repo">The repo.</param>
    /// <returns><see langword="true"/> when the filter keeps it.</returns>
    public bool Includes(WatchedRepo repo)
    {
        ArgumentNullException.ThrowIfNull(repo);
        return IsAll || _names.Contains(repo.Name);
    }
}
