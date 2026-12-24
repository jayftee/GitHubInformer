namespace GitHubInformer.Core;

/// <summary>
/// How current a Watched Repo's part of the latest Snapshot is.
/// </summary>
public enum RepoState
{
    /// <summary>Harvested by the last Harvest.</summary>
    Current,

    /// <summary>Not harvested by the last Harvest; its counts are its last good data.</summary>
    Stale,

    /// <summary>Never harvested successfully; it has no counts.</summary>
    NoDataYet,
}
