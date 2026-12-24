using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>A <c>daily_count</c> row as Dapper reads it.</summary>
/// <param name="Day">The calendar day, <c>yyyy-MM-dd</c>.</param>
/// <param name="Repo">The Watched Repo name.</param>
/// <param name="Family">The count family.</param>
/// <param name="Level">The level within the family.</param>
/// <param name="Count">The count.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record DailyCountRow(string Day, string Repo, string Family, string Level, long Count);
