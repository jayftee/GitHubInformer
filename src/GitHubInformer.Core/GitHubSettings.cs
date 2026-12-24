namespace GitHubInformer.Core;

/// <summary>
/// The <c>GitHub</c> section of the shared settings.
/// </summary>
public sealed class GitHubSettings
{
    /// <summary>Gets or sets the organization URL, e.g. <c>https://github.com/OrgRootName</c>. The REST API base is derived from it.</summary>
    public Uri? OrganizationUrl { get; set; }

    /// <summary>Gets the Watched Repo names within the organization.</summary>
    public IList<string> WatchedRepos { get; } = new List<string>();

    /// <summary>Gets the bot logins that group Open PRs (<c>GitHub:PrAuthors</c>).</summary>
    public PrAuthorSettings PrAuthors { get; } = new();

    /// <summary>Gets the organization login: the single path segment of <see cref="OrganizationUrl"/>.</summary>
    public string Organization => OrganizationUrl?.AbsolutePath.Trim('/') ?? string.Empty;

    /// <summary>Lists the Watched Repos named in <see cref="WatchedRepos"/>, in configuration order.</summary>
    /// <returns>The Watched Repos.</returns>
    public IReadOnlyList<WatchedRepo> ToWatchedRepos() => [.. WatchedRepos.Select(n => new WatchedRepo(n))];
}
