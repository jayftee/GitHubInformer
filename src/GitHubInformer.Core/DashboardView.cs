namespace GitHubInformer.Core;

/// <summary>
/// The read model behind every dashboard figure, narrowed to the Watched Repos a <see cref="RepoFilter"/> keeps.
/// </summary>
/// <param name="Filter">The repo filter applied.</param>
/// <param name="Snapshot">The latest Snapshot of the kept repos.</param>
/// <param name="History">The Daily Counts of the kept repos.</param>
public sealed record DashboardView(RepoFilter Filter, Snapshot Snapshot, DailyCountHistory History);
