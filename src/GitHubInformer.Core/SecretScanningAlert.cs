namespace GitHubInformer.Core;

/// <summary>
/// A credential or key detected in a Watched Repo by GitHub secret scanning. Counted as one figure, with no Severity. Never carries the secret value.
/// </summary>
/// <param name="Number">The alert number.</param>
/// <param name="Title">The secret type's display name.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="OpenedAt">When the alert was opened.</param>
public sealed record SecretScanningAlert(int Number, string Title, Uri HtmlUrl, DateTimeOffset OpenedAt);
