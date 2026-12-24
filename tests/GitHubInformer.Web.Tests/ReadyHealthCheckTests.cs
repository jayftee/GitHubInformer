using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web.Tests;

public sealed class ReadyHealthCheckTests : IDisposable
{
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GitHubInformer.Tests", Guid.NewGuid().ToString("N"));
    private readonly SqliteSnapshotStore _store;

    public ReadyHealthCheckTests()
    {
        _store = new SqliteSnapshotStore(Path.Combine(_folder, "githubinformer.db"));
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }

    [Fact]
    public async Task Ready_BeforeAnyHarvest_IsUnhealthy()
    {
        var result = await CheckAsync(_harvestTime);

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Theory]
    [InlineData(15, HealthStatus.Healthy)]
    [InlineData(16, HealthStatus.Unhealthy)]
    public async Task Ready_LastHarvestAgainstStaleWarning_UnhealthyOnceOlder(int minutesSinceHarvest, HealthStatus expected)
    {
        await HarvestAsync(new RepoHarvest(new WatchedRepo("repo13"), new RepoSignals([])));

        var result = await CheckAsync(_harvestTime.AddMinutes(minutesSinceHarvest));

        Assert.Equal(expected, result.Status);
    }

    [Fact]
    public async Task Ready_LatestHarvestFailedForEveryRepo_JudgedOnLastSuccessfulHarvest()
    {
        await HarvestAsync(new RepoHarvest(new WatchedRepo("repo13"), new RepoSignals([])));
        await HarvestAsync(new RepoHarvest(new WatchedRepo("repo13"), null, "401 Bad credentials"), minutesLater: 20);

        var result = await CheckAsync(_harvestTime.AddMinutes(20));

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    private Task HarvestAsync(RepoHarvest repo, int minutesLater = 0)
    {
        var at = _harvestTime.AddMinutes(minutesLater);
        return _store.SaveHarvestAsync(new HarvestResult(at, DateOnly.FromDateTime(at.UtcDateTime), [repo]), TestContext.Current.CancellationToken);
    }

    private Task<HealthCheckResult> CheckAsync(DateTimeOffset now)
    {
        var check = new HarvestFreshnessHealthCheck(_store, Options.Create(new SharedSettings { StaleWarningAfterMinutes = 15 }), new FixedClock(now));
        return check.CheckHealthAsync(new HealthCheckContext(), TestContext.Current.CancellationToken);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
