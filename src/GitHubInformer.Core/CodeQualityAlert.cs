namespace GitHubInformer.Core;

/// <summary>
/// A finding raised by code scanning (such as CodeQL) on a Watched Repo's own code.
/// </summary>
/// <param name="Number">The alert number.</param>
/// <param name="Title">The rule description.</param>
/// <param name="Level">The Severity of a security finding, otherwise Error, Warning or Note.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="OpenedAt">When the alert was opened.</param>
public sealed record CodeQualityAlert(int Number, string Title, CodeQualityLevel Level, Uri HtmlUrl, DateTimeOffset OpenedAt);
