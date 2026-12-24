using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class SnapshotCountsTests : IDisposable
{
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_harvestTime);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Counts_AfterHarvest_ShowEachFamilyAndLevelPerWatchedRepoAndTotal()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42, 43);
        _gitHub.SetOpenPrs("repo35", 7);
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.High), (2, Severity.High));
        _gitHub.SetDependabotAlerts("repo35", (3, Severity.High));
        _gitHub.SetCodeQualityAlerts("repo35", (4, CodeQualityLevel.Error), (5, CodeQualityLevel.Error));
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);

        Assert.Equal(_harvestTime, counts.LastHarvestedAt);
        Assert.False(counts.IsStale);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 4), counts.Totals);
        Assert.Contains(new SignalCount(CountFamily.Dependabot, nameof(Severity.High), 3), counts.Totals);
        Assert.Contains(new SignalCount(CountFamily.CodeQuality, nameof(CodeQualityLevel.Error), 2), counts.Totals);
        var exb = counts.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal(RepoState.Current, exb.State);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 3), exb.Counts);
    }

    [Fact]
    public async Task Counts_WatchedRepoNeverHarvested_IsNoDataYetAndExcludedFromTotals()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        await HarvestAsync(Settings("repo13"));
        _gitHub.SetOpenPrs("repo1-new", 1, 2);

        var counts = await ReadCountsAsync(Settings("repo13", "repo1-new"));

        var newRepo = counts.Repos.Single(r => r.Repo.Name == "repo1-new");
        Assert.Equal(RepoState.NoDataYet, newRepo.State);
        Assert.Null(newRepo.LastHarvestedAt);
        Assert.Empty(newRepo.Counts);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 1), counts.Totals);
    }

    [Fact]
    public async Task Counts_BeforeAnyHarvest_EveryRepoIsNoDataYetAndDataIsStale()
    {
        var counts = await ReadCountsAsync(Settings("repo13"));

        Assert.Null(counts.LastHarvestedAt);
        Assert.True(counts.IsStale);
        Assert.Equal(RepoState.NoDataYet, Assert.Single(counts.Repos).State);
        Assert.Empty(counts.Totals);
    }

    [Theory]
    [InlineData(15, false)]
    [InlineData(16, true)]
    public async Task Counts_LastHarvestOlderThanStaleWarning_IsStale(int minutesSinceHarvest, bool expectedStale)
    {
        var settings = Settings("repo13");
        settings.StaleWarningAfterMinutes = 15;
        _gitHub.SetOpenPrs("repo13");
        await HarvestAsync(settings);
        _clock.Advance(TimeSpan.FromMinutes(minutesSinceHarvest));

        var counts = await ReadCountsAsync(settings);

        Assert.Equal(expectedStale, counts.IsStale);
    }

    [Fact]
    public async Task Counts_RepoMissedByLastHarvest_IsStaleWithItsOwnTimeAndLastGoodCounts()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42);
        _gitHub.SetOpenPrs("repo35", 7);
        await HarvestAsync(Settings("repo13", "repo35"));
        _clock.Advance(TimeSpan.FromMinutes(5));
        await HarvestAsync(Settings("repo35"));

        var counts = await ReadCountsAsync(Settings("repo13", "repo35"));

        var exb = counts.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal(RepoState.Stale, exb.State);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 2), exb.Counts);
        Assert.Equal(RepoState.Current, counts.Repos.Single(r => r.Repo.Name == "repo35").State);
    }

    [Fact]
    public async Task Counts_FamilyNotEnabledOnRepo_IsNotEnabledExcludedFromTotalsAndShownInCoverage()
    {
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.Error));
        _gitHub.SetCodeQualityAlerts("repo35", (2, CodeQualityLevel.Error), (3, CodeQualityLevel.Error));
        _gitHub.SetNotEnabled("repo35", CountFamily.CodeQuality);
        _gitHub.SetDependabotAlerts("repo35", (4, Severity.High));
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);

        Assert.Contains(new SignalCount(CountFamily.CodeQuality, nameof(CodeQualityLevel.Error), 1), counts.Totals);
        Assert.Contains(new SignalCount(CountFamily.Dependabot, nameof(Severity.High), 1), counts.Totals);
        var skills = counts.Repos.Single(r => r.Repo.Name == "repo35");
        Assert.Equal([CountFamily.CodeQuality], skills.NotEnabledFamilies);
        Assert.DoesNotContain(skills.Counts, c => c.Family == CountFamily.CodeQuality);
        Assert.Contains(new FamilyCoverage(CountFamily.CodeQuality, 1, 2), counts.Coverage);
        Assert.Contains(new FamilyCoverage(CountFamily.Dependabot, 2, 2), counts.Coverage);
    }

    [Fact]
    public async Task Counts_RepoHarvestFails_KeepsLastGoodCountsMarkedStaleWithItsError()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42);
        _gitHub.SetOpenPrs("repo35", 7);
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);
        _clock.Advance(TimeSpan.FromMinutes(5));
        _gitHub.SetOpenPrs("repo35", 7, 8);
        _gitHub.SetFailure("repo13");

        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);
        Assert.Equal(_harvestTime.AddMinutes(5), counts.LastHarvestedAt);
        var exb = counts.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal(RepoState.Stale, exb.State);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 2), exb.Counts);
        Assert.Equal(new RepoFailure(_harvestTime.AddMinutes(5), "repo13 is unreachable."), exb.Failure);
        var skills = counts.Repos.Single(r => r.Repo.Name == "repo35");
        Assert.Equal(RepoState.Current, skills.State);
        Assert.Null(skills.Failure);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 4), counts.Totals);
    }

    [Fact]
    public async Task Counts_RepoFailedThenSucceeds_IsCurrentWithoutError()
    {
        var settings = Settings("repo13");
        _gitHub.SetFailure("repo13");
        await HarvestAsync(settings);
        _clock.Advance(TimeSpan.FromMinutes(5));
        _gitHub.SetOpenPrs("repo13", 41);

        await HarvestAsync(settings);

        var exb = Assert.Single((await ReadCountsAsync(settings)).Repos);
        Assert.Equal(RepoState.Current, exb.State);
        Assert.Null(exb.Failure);
    }

    [Fact]
    public async Task Counts_RepoNeverHarvestedSuccessfully_IsNoDataYetWithLatestErrorAndExcludedFromTotals()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetFailure("repo1-typo", new HttpRequestException("404 Not Found from pulls: Not Found"));
        var settings = Settings("repo13", "repo1-typo");

        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);
        var typo = counts.Repos.Single(r => r.Repo.Name == "repo1-typo");
        Assert.Equal(RepoState.NoDataYet, typo.State);
        Assert.Equal(new RepoFailure(_harvestTime, "404 Not Found from pulls: Not Found"), typo.Failure);
        Assert.Empty(typo.Counts);
        Assert.Contains(new SignalCount(CountFamily.OpenPr, nameof(PrGroup.Human), 1), counts.Totals);
        Assert.Contains(new FamilyCoverage(CountFamily.CodeQuality, 1, 1), counts.Coverage);
    }

    [Fact]
    public async Task Counts_RepoTimesOut_FailsThatRepoOnly()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetFailure("repo1-slow", new TaskCanceledException("The request was canceled due to the configured HttpClient.Timeout of 100 seconds elapsing.", new TimeoutException()));
        var settings = Settings("repo13", "repo1-slow");

        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);
        Assert.Equal(RepoState.Current, counts.Repos.Single(r => r.Repo.Name == "repo13").State);
        var slow = counts.Repos.Single(r => r.Repo.Name == "repo1-slow");
        Assert.Equal(RepoState.NoDataYet, slow.State);
        Assert.Contains("Timeout", slow.Failure?.Error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Counts_EveryRepoFails_LastHarvestTimeDoesNotMoveSoDataTurnsStale()
    {
        var settings = Settings("repo13");
        settings.StaleWarningAfterMinutes = 15;
        _gitHub.SetOpenPrs("repo13", 41);
        await HarvestAsync(settings);
        _gitHub.SetFailure("repo13");
        _clock.Advance(TimeSpan.FromMinutes(20));

        await HarvestAsync(settings);

        var counts = await ReadCountsAsync(settings);
        Assert.Equal(_harvestTime, counts.LastHarvestedAt);
        Assert.True(counts.IsStale);
        var exb = Assert.Single(counts.Repos);
        Assert.Equal(RepoState.Stale, exb.State);
        Assert.Equal(_harvestTime.AddMinutes(20), exb.Failure?.FailedAt);
    }

    private static SharedSettings Settings(params string[] watchedRepos)
    {
        var settings = new SharedSettings();
        foreach (var repo in watchedRepos)
        {
            settings.GitHub.WatchedRepos.Add(repo);
        }

        return settings;
    }

    private async Task HarvestAsync(SharedSettings settings)
    {
        var harvester = new Harvester(_gitHub, new SqliteSnapshotStore(_database.Path), Options.Create(settings), _clock);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
    }

    private async Task<SnapshotCounts> ReadCountsAsync(SharedSettings settings)
    {
        var snapshot = await new SqliteSnapshotStore(_database.Path).GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        return SnapshotCounts.From(snapshot, settings, _clock.GetUtcNow());
    }
}
