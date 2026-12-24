using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>A <c>secret_scanning_alert</c> row as Dapper reads it.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="Number">The alert number.</param>
/// <param name="Title">The secret type's display name.</param>
/// <param name="HtmlUrl">The alert page on GitHub.</param>
/// <param name="OpenedAt">When it was opened, round-trip formatted.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record SecretScanningAlertRow(string Repo, long Number, string Title, string HtmlUrl, string OpenedAt);
