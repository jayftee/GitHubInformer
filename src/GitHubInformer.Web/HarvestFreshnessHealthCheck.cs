using GitHubInformer.Core;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web;

/// <summary>
/// The <c>/health/ready</c> check: unhealthy (503) when the last successful Harvest is older than <c>StaleWarningAfterMinutes</c>,
/// or there has been none, so a monitor can detect a dead Collector or an expired PAT.
/// </summary>
public sealed class HarvestFreshnessHealthCheck : IHealthCheck
{
    /// <summary>The tag of the checks <c>/health/ready</c> runs.</summary>
    public const string ReadyTag = "ready";

    private readonly ISnapshotStore _store;
    private readonly IOptions<SharedSettings> _settings;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="HarvestFreshnessHealthCheck"/> class.</summary>
    /// <param name="store">The Snapshot store, only read.</param>
    /// <param name="settings">The shared settings giving the stale threshold.</param>
    /// <param name="clock">The clock judging staleness.</param>
    public HarvestFreshnessHealthCheck(ISnapshotStore store, IOptions<SharedSettings> settings, TimeProvider clock)
    {
        _store = store;
        _settings = settings;
        _clock = clock;
    }

    /// <inheritdoc />
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        var snapshot = await _store.GetLatestSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var minutes = _settings.Value.StaleWarningAfterMinutes;
        return snapshot.IsStale(_clock.GetUtcNow(), minutes)
            ? HealthCheckResult.Unhealthy(snapshot.LastHarvestedAt is { } last
                ? $"Last Harvest at {last:O} is older than {minutes} minutes."
                : "No Harvest yet.")
            : HealthCheckResult.Healthy($"Last Harvest at {snapshot.LastHarvestedAt:O}.");
    }
}
