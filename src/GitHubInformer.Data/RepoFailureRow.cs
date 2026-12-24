using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>A <c>repo_failure</c> row as Dapper reads it.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="FailedAt">When the failing Harvest ran, round-trip formatted.</param>
/// <param name="Error">What failed.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record RepoFailureRow(string Repo, string FailedAt, string Error);
