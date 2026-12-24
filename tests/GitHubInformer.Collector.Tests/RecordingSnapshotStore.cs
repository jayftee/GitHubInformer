using System.Collections.Concurrent;
using GitHubInformer.Core;

namespace GitHubInformer.Collector.Tests;

/// <summary>
/// In-memory store that records every Harvest saved, and can fail the next save as a broken database would.
/// </summary>
internal sealed class RecordingSnapshotStore : ISnapshotStore
{
    private readonly ConcurrentQueue<HarvestResult> _saved = new();
    private Exception? _nextSaveFailure;

    /// <summary>Gets the Harvests saved, oldest first.</summary>
    public IReadOnlyCollection<HarvestResult> Saved => _saved;

    /// <summary>Makes the next save throw the given exception.</summary>
    /// <param name="exception">The exception.</param>
    public void FailNextSave(Exception exception) => _nextSaveFailure = exception;

    /// <inheritdoc />
    public Task SaveHarvestAsync(HarvestResult harvest, CancellationToken cancellationToken)
    {
        var failure = Interlocked.Exchange(ref _nextSaveFailure, null);
        if (failure is not null)
        {
            return Task.FromException(failure);
        }

        _saved.Enqueue(harvest);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task PurgeDailyCountsBeforeAsync(DateOnly firstKeptDay, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task PurgeActivityBeforeAsync(DateTimeOffset firstKept, CancellationToken cancellationToken) => Task.CompletedTask;

    /// <inheritdoc />
    public Task<ActivityLog> GetActivityAsync(DateTimeOffset since, CancellationToken cancellationToken) => Task.FromResult(new ActivityLog([]));

    /// <inheritdoc />
    public Task<Snapshot> GetLatestSnapshotAsync(CancellationToken cancellationToken) => throw new NotSupportedException();

    /// <inheritdoc />
    public Task<DailyCountHistory> GetDailyCountsAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
}
