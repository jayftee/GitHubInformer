namespace GitHubInformer.Core;

/// <summary>
/// How many Watched Repos with data have one Alert Family enabled, e.g. "Code Quality enabled on 21 of 25 repos".
/// </summary>
/// <param name="Family">The <see cref="CountFamily"/> name.</param>
/// <param name="Enabled">The repos with data on which the family is enabled.</param>
/// <param name="Of">The repos with data (current or stale); No data yet repos are not counted.</param>
public sealed record FamilyCoverage(string Family, int Enabled, int Of);
