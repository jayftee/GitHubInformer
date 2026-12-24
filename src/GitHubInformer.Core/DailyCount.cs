namespace GitHubInformer.Core;

/// <summary>
/// One Watched Repo's count for one family and level on one calendar day, as of that day's last successful Harvest.
/// </summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="Day">The calendar day, in the Collector's local time zone.</param>
/// <param name="Family">The count family, see <see cref="CountFamily"/>.</param>
/// <param name="Level">The level within the family.</param>
/// <param name="Count">The count.</param>
public sealed record DailyCount(WatchedRepo Repo, DateOnly Day, string Family, string Level, int Count);
