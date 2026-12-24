using GitHubInformer.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Collector.Tests;

/// <summary>
/// The Harvest loop: real <see cref="Harvester"/>s over a scripted GitHub and an in-memory store, driven by a fake clock.
/// </summary>
public sealed class HarvestWorkerTests : IAsyncDisposable
{
    private const int IntervalMinutes = 15;

    private readonly ScriptedGitHub _gitHub = new();
    private readonly RecordingSnapshotStore _store = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero));
    private readonly LogCapture _log = new();
    private readonly SharedSettings _settings = new() { HarvestIntervalMinutes = IntervalMinutes, DatabasePath = "unused" };
    private readonly ServiceProvider _services;
    private readonly ILoggerFactory _loggerFactory;
    private readonly HarvestWorker _worker;

    public HarvestWorkerTests()
    {
        _settings.GitHub.WatchedRepos.Add("repo13");
        _settings.GitHub.WatchedRepos.Add("repo35");
        _services = new ServiceCollection()
            .AddSingleton<IGitHubDataSource>(_gitHub)
            .AddSingleton<ISnapshotStore>(_store)
            .AddSingleton(Options.Create(_settings))
            .AddSingleton<TimeProvider>(_clock)
            .AddTransient<Harvester>()
            .BuildServiceProvider();
        _loggerFactory = LoggerFactory.Create(logging => logging.AddProvider(_log));
        _worker = new HarvestWorker(
            _services.GetRequiredService<IServiceScopeFactory>(),
            Options.Create(_settings),
            _clock,
            _loggerFactory.CreateLogger<HarvestWorker>());
    }

    public async ValueTask DisposeAsync()
    {
        await _worker.StopAsync(CancellationToken.None);
        _worker.Dispose();
        _loggerFactory.Dispose();
        _log.Dispose();
        await _services.DisposeAsync();
    }

    [Fact]
    public async Task Harvest_RunsAtStart_AndLogsWhatWasStored()
    {
        _gitHub.SetOpenPrs("repo13", 2);
        _gitHub.SetOpenPrs("repo35", 1);
        _gitHub.RateLimitRemaining = 4321;

        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitForHarvestsStoredAsync(1);

        var harvest = Assert.Single(_store.Saved);
        Assert.Equal(_clock.GetUtcNow(), harvest.HarvestedAt);
        Assert.Equal(
            "Harvest of 2 Watched Repos stored: 2 succeeded, 0 failed, 3 Open PRs; GitHub rate limit remaining: 4321.",
            Assert.Single(_log.MessagesAt(LogLevel.Information)));
    }

    [Fact]
    public async Task Harvest_RunsAgainOnEachHarvestInterval()
    {
        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitForHarvestsStoredAsync(1);

        _clock.Advance(TimeSpan.FromMinutes(IntervalMinutes - 1));
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.Single(_store.Saved);

        _clock.Advance(TimeSpan.FromMinutes(1));
        await WaitForHarvestsStoredAsync(2);
        _clock.Advance(TimeSpan.FromMinutes(IntervalMinutes));
        await WaitForHarvestsStoredAsync(3);

        Assert.Equal(
            [0, IntervalMinutes, 2 * IntervalMinutes],
            _store.Saved.Select(h => (h.HarvestedAt - _store.Saved.First().HarvestedAt).TotalMinutes));
    }

    [Fact]
    public async Task FailedRepo_IsLoggedAsAWarning_AndTheOthersAreStillStored()
    {
        _gitHub.SetOpenPrs("repo13", 1);
        _gitHub.SetFailure("repo35", "repo35 is unreachable.");

        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitForHarvestsStoredAsync(1);

        Assert.Equal(
            "Harvest of repo35 failed; it keeps its last good data, marked stale: repo35 is unreachable.",
            Assert.Single(_log.MessagesAt(LogLevel.Warning)));
        Assert.Equal(
            "Harvest of 2 Watched Repos stored: 1 succeeded, 1 failed, 1 Open PRs; GitHub rate limit remaining: (null).",
            Assert.Single(_log.MessagesAt(LogLevel.Information)));
        Assert.Empty(_log.MessagesAt(LogLevel.Error));
    }

    [Fact]
    public async Task EveryRepoFailing_IsLoggedAsAnError()
    {
        _gitHub.SetFailure("repo13", "Bad credentials.");
        _gitHub.SetFailure("repo35", "Bad credentials.");

        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitForHarvestsStoredAsync(1);

        Assert.Equal(2, _log.MessagesAt(LogLevel.Warning).Count);
        Assert.Equal(
            "Harvest failed for every Watched Repo; nothing was updated or purged.",
            Assert.Single(_log.MessagesAt(LogLevel.Error)));
    }

    [Fact]
    public async Task FailingHarvest_IsLogged_AndTheNextIntervalHarvestsAgain()
    {
        var failure = new InvalidOperationException("The database is locked.");
        _store.FailNextSave(failure);

        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await _log.WaitForAsync(e => e.Level == LogLevel.Error);

        var error = Assert.Single(_log.Entries, e => e.Level == LogLevel.Error);
        Assert.Equal("Harvest failed; the previous Snapshot is kept.", error.Message);
        Assert.Same(failure, error.Exception);
        Assert.Empty(_store.Saved);

        _clock.Advance(TimeSpan.FromMinutes(IntervalMinutes));
        await WaitForHarvestsStoredAsync(1);
        Assert.Single(_store.Saved);
    }

    [Fact]
    public async Task Cancellation_BetweenHarvests_StopsTheLoopCleanly()
    {
        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await WaitForHarvestsStoredAsync(1);

        await _worker.StopAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromMinutes(IntervalMinutes * 3));
        await Task.Delay(100, TestContext.Current.CancellationToken);

        Assert.True(_worker.ExecuteTask!.IsCompleted);
        Assert.False(_worker.ExecuteTask.IsFaulted);
        Assert.Single(_store.Saved);
        Assert.DoesNotContain(_log.Entries, e => e.Level >= LogLevel.Warning);
    }

    [Fact]
    public async Task Cancellation_DuringAHarvest_StopsWithoutLoggingAFailedHarvest()
    {
        _gitHub.HangUntilCancelled = true;

        await _worker.StartAsync(TestContext.Current.CancellationToken);
        await Eventually.TrueAsync(() => _gitHub.Calls > 0, "the Harvest to reach GitHub");
        await _worker.StopAsync(TestContext.Current.CancellationToken);

        Assert.True(_worker.ExecuteTask!.IsCanceled);
        Assert.Empty(_store.Saved);
        Assert.Empty(_log.Entries);
    }

    private Task WaitForHarvestsStoredAsync(int count) =>
        _log.WaitForAsync(e => e.Level == LogLevel.Information && e.Message.StartsWith("Harvest of ", StringComparison.Ordinal), count);
}
