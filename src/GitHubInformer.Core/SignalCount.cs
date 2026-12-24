namespace GitHubInformer.Core;

/// <summary>
/// One count a Harvest captured for a Watched Repo, kept as that repo's Daily Count for the day.
/// </summary>
/// <param name="Family">The count family: an Alert Family or Open PR, see <see cref="CountFamily"/>.</param>
/// <param name="Level">The level within the family, e.g. a Severity, or <see cref="CountLevel.All"/>.</param>
/// <param name="Count">How many items the repo has at that family and level.</param>
public sealed record SignalCount(string Family, string Level, int Count);
