using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>An <c>open_pr</c> row as Dapper reads it.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="Number">The pull request number.</param>
/// <param name="Title">The pull request title.</param>
/// <param name="HtmlUrl">The pull request page on GitHub.</param>
/// <param name="OpenedAt">When it was opened, round-trip formatted.</param>
/// <param name="Author">The login that opened it; <see langword="null"/> for rows written before authors were kept.</param>
/// <param name="PrGroup">Its <see cref="Core.PrGroup"/> name; <see langword="null"/> for rows written before PR groups existed.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record OpenPrRow(string Repo, long Number, string Title, string HtmlUrl, string OpenedAt, string? Author, string? PrGroup);
