namespace GitHubInformer.Core;

/// <summary>
/// One item that closed on a Watched Repo: an alert remediated, dismissed or auto-dismissed, or a pull request merged or
/// closed. Keyed by repo, Signal and number; the Collector upserts it from GitHub's current state on every Harvest.
/// </summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="Signal">The Signal the item belongs to; pull requests are <see cref="Signal.OpenPrs"/>.</param>
/// <param name="Number">The alert or pull request number.</param>
/// <param name="Outcome">How it closed.</param>
/// <param name="ClosedAt">When it closed: the merge time of a Merged PR, otherwise GitHub's close, fix, dismissal or resolution time.</param>
/// <param name="Title">The alert or pull request title.</param>
/// <param name="HtmlUrl">Its page on GitHub.</param>
/// <param name="OpenedAt">When it was opened.</param>
public sealed record Activity(
    WatchedRepo Repo,
    Signal Signal,
    int Number,
    ActivityOutcome Outcome,
    DateTimeOffset ClosedAt,
    string Title,
    Uri HtmlUrl,
    DateTimeOffset OpenedAt)
{
    /// <summary>Gets its Level, one of <see cref="Signal.Levels"/>: the Severity of an alert, the <see cref="PrGroup"/> name of a pull request (set at Harvest).</summary>
    public string Level { get; init; } = CountLevel.All;

    /// <summary>Gets the login of who closed it (merged it, dismissed it, resolved it), or <see langword="null"/> when GitHub doesn't say; a blank login is <see langword="null"/>.</summary>
    public string? Actor
    {
        get;
        init => field = NullIfBlank(value);
    }

    /// <summary>Gets a dismissal's reason, or <see langword="null"/>.</summary>
    public string? Reason { get; init; }

    /// <summary>Gets a dismissal's comment, or <see langword="null"/>; a blank comment is <see langword="null"/>.</summary>
    public string? Comment
    {
        get;
        init => field = NullIfBlank(value);
    }

    /// <summary>Gets a value indicating whether it is a dismissal without a comment: undocumented risk acceptance, flagged on the page.</summary>
    public bool IsDismissedWithoutComment => Outcome == ActivityOutcome.Dismissed && Comment is null;

    /// <summary>Gets the login of the account that opened a pull request, used at Harvest to set its PR group; not stored.</summary>
    public string? Author { get; init; }

    /// <summary>Gets a value indicating whether GitHub reports a pull request's author as a bot; not stored.</summary>
    public bool AuthorIsBot { get; init; }

    private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;
}
