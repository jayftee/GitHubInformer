using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>A <c>repo_state</c> row as Dapper reads it.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="LastHarvestedAt">The repo's last-harvested time, round-trip formatted.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record RepoStateRow(string Repo, string LastHarvestedAt);
