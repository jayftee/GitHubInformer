namespace GitHubInformer.Core;

/// <summary>
/// Stores Harvests and serves the latest Snapshot. The Collector is the only writer; every other host only reads.
/// </summary>
public interface ISnapshotStore
{
    /// <summary>
    /// Replaces each harvested Watched Repo's part of the latest Snapshot, overwrites its Daily Counts for the Harvest day,
    /// upserts its Activity (removing the Activity of items open again) and records the Harvest. A failed repo keeps everything.
    /// </summary>
    /// <param name="harvest">The Harvest to store.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the Harvest is stored.</returns>
    Task SaveHarvestAsync(HarvestResult harvest, CancellationToken cancellationToken);

    /// <summary>Deletes the Daily Counts of every day before the given one. Called only after a successful Harvest.</summary>
    /// <param name="firstKeptDay">The oldest day whose Daily Counts are kept.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>A task that completes when the old Daily Counts are deleted.</returns>
    Task PurgeDailyCountsBeforeAsync(DateOnly firstKeptDay, CancellationToken cancellationToken);

    /// <summary>Deletes the Activity that closed before the given time. Called only after a successful Harvest.</summary>
    /// <param name="firstKept">The retention start: Activity closed at or after it is kept.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns>A task that completes when the old Activity is deleted.</returns>
    Task PurgeActivityBeforeAsync(DateTimeOffset firstKept, CancellationToken cancellationToken);

    /// <summary>Reads the Activity that closed at or after a time.</summary>
    /// <param name="since">The earliest close time to read, e.g. a period's start.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The Activity, newest first; empty before the first Harvest.</returns>
    Task<ActivityLog> GetActivityAsync(DateTimeOffset since, CancellationToken cancellationToken);

    /// <summary>Reads the latest Snapshot.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The latest Snapshot; empty, with no last-harvested time, before the first Harvest.</returns>
    Task<Snapshot> GetLatestSnapshotAsync(CancellationToken cancellationToken);

    /// <summary>Reads every stored Daily Count.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The Daily Count history; empty before the first Harvest.</returns>
    Task<DailyCountHistory> GetDailyCountsAsync(CancellationToken cancellationToken);
}
