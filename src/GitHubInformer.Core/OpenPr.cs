namespace GitHubInformer.Core;

/// <summary>
/// An open pull request on a Watched Repo, with who opened it and its PR group.
/// </summary>
/// <param name="Number">The pull request number.</param>
/// <param name="Title">The pull request title.</param>
/// <param name="HtmlUrl">The pull request page on GitHub.</param>
/// <param name="OpenedAt">When the pull request was opened.</param>
public sealed record OpenPr(int Number, string Title, Uri HtmlUrl, DateTimeOffset OpenedAt)
{
    /// <summary>Gets the login of the account that opened it, or <see langword="null"/> when unknown.</summary>
    public string? Author { get; init; }

    /// <summary>Gets a value indicating whether GitHub reports that account as a bot.</summary>
    public bool AuthorIsBot { get; init; }

    /// <summary>Gets its PR group, set at Harvest from <see cref="PrAuthorSettings"/>; Human until classified.</summary>
    public PrGroup Group { get; init; } = PrGroup.Human;
}
