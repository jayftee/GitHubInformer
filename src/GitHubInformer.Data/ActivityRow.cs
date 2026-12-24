using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>An <c>activity</c> row as Dapper reads it.</summary>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="Signal">The <see cref="Core.Signal.Key"/> of the Signal the item belongs to.</param>
/// <param name="Number">The alert or pull request number.</param>
/// <param name="Outcome">The <see cref="Core.ActivityOutcome"/> name.</param>
/// <param name="ClosedAt">When it closed, round-trip formatted.</param>
/// <param name="Actor">Who closed it, if known.</param>
/// <param name="Reason">A dismissal's reason, if any.</param>
/// <param name="Comment">A dismissal's comment, if any.</param>
/// <param name="Level">Its Level; the PR group name for a pull request.</param>
/// <param name="Title">Its title.</param>
/// <param name="HtmlUrl">Its page on GitHub.</param>
/// <param name="OpenedAt">When it was opened, round-trip formatted.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record ActivityRow(
    string Repo,
    string Signal,
    long Number,
    string Outcome,
    string ClosedAt,
    string? Actor,
    string? Reason,
    string? Comment,
    string Level,
    string Title,
    string HtmlUrl,
    string OpenedAt);
