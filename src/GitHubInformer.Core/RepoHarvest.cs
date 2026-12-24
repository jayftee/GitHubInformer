using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Core;

/// <summary>
/// The outcome of one Harvest for one Watched Repo: its signals, or the error that failed it.
/// </summary>
/// <param name="Repo">The Watched Repo.</param>
/// <param name="Signals">Its signals at Harvest time, or <see langword="null"/> when its Harvest failed.</param>
/// <param name="Error">Why its Harvest failed, or <see langword="null"/> when it succeeded.</param>
public sealed record RepoHarvest(WatchedRepo Repo, RepoSignals? Signals, string? Error = null)
{
    /// <summary>Gets a value indicating whether the repo's Harvest succeeded, so its <see cref="Signals"/> replace its part of the latest Snapshot.</summary>
    [MemberNotNullWhen(true, nameof(Signals))]
    [MemberNotNullWhen(false, nameof(Error))]
    public bool Succeeded => Signals is not null;
}
