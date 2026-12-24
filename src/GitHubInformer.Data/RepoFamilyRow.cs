using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>A <c>repo_not_enabled</c> row as Dapper reads it: one Alert Family that is Not enabled on one Watched Repo.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="Family">The <see cref="Core.CountFamily"/> name.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record RepoFamilyRow(string Repo, string Family);
