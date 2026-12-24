namespace GitHubInformer.Core;

/// <summary>One open item behind a drill-down count: an alert or an Open PR.</summary>
/// <param name="Level">The level, as listed in <see cref="Signal.Levels"/>.</param>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="Number">The alert or PR number.</param>
/// <param name="Title">The title.</param>
/// <param name="HtmlUrl">The item's page on GitHub.</param>
/// <param name="OpenedAt">When it was opened.</param>
public sealed record DrillDownItem(string Level, WatchedRepo Repo, int Number, string Title, Uri HtmlUrl, DateTimeOffset OpenedAt);
