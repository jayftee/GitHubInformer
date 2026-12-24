using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class HarvestTests : IDisposable
{
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_harvestTime);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Harvest_StoresOpenPrCountsPerWatchedRepo_ReadSideShowsTotalAndLastHarvestedTime()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42, 43);
        _gitHub.SetOpenPrs("repo35");
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, "repo13", "repo35").HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, snapshot.Repos.Sum(r => r.OpenPrCount));
        Assert.Equal(_harvestTime, snapshot.LastHarvestedAt);
        Assert.Equal(3, snapshot.Repos.Single(r => r.Repo.Name == "repo13").OpenPrCount);
        Assert.Equal(0, snapshot.Repos.Single(r => r.Repo.Name == "repo35").OpenPrCount);
    }

    [Fact]
    public async Task Harvest_RunTwice_LatestSnapshotReplacesPreviousCounts()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13");
        _gitHub.SetOpenPrs("repo13", 41, 42);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromMinutes(5));
        _gitHub.SetOpenPrs("repo13", 42);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await new SqliteSnapshotStore(_database.Path).GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, snapshot.Repos.Sum(r => r.OpenPrCount));
        Assert.Equal(_harvestTime.AddMinutes(5), snapshot.LastHarvestedAt);
    }

    [Fact]
    public async Task Harvest_DependabotAndMalwareAlerts_VulnerabilityTotalCountsEveryLevelAndMalwareCountsEveryAlert()
    {
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High), (3, Severity.High), (4, Severity.Medium), (5, Severity.Low));
        _gitHub.SetMalwareAlerts("repo13", 6);
        _gitHub.SetDependabotAlerts("repo35", (7, Severity.Critical), (8, Severity.Low), (9, Severity.Low));
        _gitHub.SetMalwareAlerts("repo35", 10, 11);
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, "repo13", "repo35").HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(8, snapshot.Total(Signal.Dependabot));
        Assert.Equal(2, snapshot.DependabotCount(Severity.Critical));
        Assert.Equal(2, snapshot.DependabotCount(Severity.High));
        Assert.Equal(3, snapshot.Total(Signal.Malware));
        var exb = snapshot.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal([1, 2, 1, 1], new[] { Severity.Critical, Severity.High, Severity.Medium, Severity.Low }.Select(exb.DependabotCount));
        Assert.Equal(1, exb.MalwareCount);
        Assert.Equal(
            new DependabotAlert(4, "Advisory 4", Severity.Medium, new Uri("https://github.com/OrgRootName/repo13/security/dependabot/4"), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
            exb.DependabotAlerts.Single(a => a.Number == 4));
        Assert.Equal(
            new MalwareAlert(6, "Malware 6", new Uri("https://github.com/OrgRootName/repo13/security/dependabot/6"), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
            Assert.Single(exb.MalwareAlerts));
    }

    [Fact]
    public async Task Harvest_AlertsResolvedSinceLastHarvest_DisappearFromTheLatestSnapshot()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13");
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High));
        _gitHub.SetMalwareAlerts("repo13", 3);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetDependabotAlerts("repo13", (2, Severity.High));
        _gitHub.SetMalwareAlerts("repo13");

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, snapshot.Total(Signal.Dependabot));
        Assert.Equal(0, snapshot.DependabotCount(Severity.Critical));
        Assert.Equal(0, snapshot.Total(Signal.Malware));
    }

    [Fact]
    public async Task Harvest_CodeQualityAlerts_SnapshotKeepsEveryLevelAndTotalCountsEveryLevel()
    {
        _gitHub.SetCodeQualityAlerts(
            "repo13",
            (1, CodeQualityLevel.Critical),
            (2, CodeQualityLevel.High),
            (3, CodeQualityLevel.Medium),
            (4, CodeQualityLevel.Low),
            (5, CodeQualityLevel.Error),
            (6, CodeQualityLevel.Error),
            (7, CodeQualityLevel.Warning),
            (8, CodeQualityLevel.Note));
        _gitHub.SetCodeQualityAlerts("repo35", (9, CodeQualityLevel.High), (10, CodeQualityLevel.Warning));
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, "repo13", "repo35").HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(10, snapshot.Total(Signal.CodeQuality));
        Assert.Equal([1, 2, 2], new[] { CodeQualityLevel.Critical, CodeQualityLevel.High, CodeQualityLevel.Error }.Select(snapshot.CodeQualityCount));
        var exb = snapshot.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal([1, 1, 1, 1, 2, 1, 1], Enum.GetValues<CodeQualityLevel>().Select(exb.CodeQualityCount));
        Assert.Equal(
            new CodeQualityAlert(7, "Rule 7", CodeQualityLevel.Warning, new Uri("https://github.com/OrgRootName/repo13/security/code-scanning/7"), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
            exb.CodeQualityAlerts.Single(a => a.Number == 7));
    }

    [Fact]
    public async Task DailyCounts_CodeQuality_DeltaVersusYesterdayPerLevel()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13");
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.High), (2, CodeQualityLevel.Note));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetCodeQualityAlerts("repo13", (3, CodeQualityLevel.Error), (4, CodeQualityLevel.Error), (2, CodeQualityLevel.Note));

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, history.DeltaSinceYesterday(Signal.CodeQuality.Includes));
        Assert.Equal(-1, history.DeltaSinceYesterday(c => c.Family == CountFamily.CodeQuality && c.Level == "High"));
        Assert.Equal(2, history.DeltaSinceYesterday(c => c.Family == CountFamily.CodeQuality && c.Level == "Error"));
        Assert.Equal(0, history.DeltaSinceYesterday(c => c.Family == CountFamily.CodeQuality && c.Level == "Note"));
    }

    [Fact]
    public async Task Harvest_SecretScanningAlerts_StoredPerRepoAndCountedAsOneFigureWithDailyDelta()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13", "repo35");
        _gitHub.SetSecretScanningAlerts("repo13", 1);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetSecretScanningAlerts("repo13", 1, 2);
        _gitHub.SetSecretScanningAlerts("repo35", 5);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, snapshot.Total(Signal.Secrets));
        var exb = snapshot.Repos.Single(r => r.Repo.Name == "repo13");
        Assert.Equal(2, exb.SecretScanningCount);
        Assert.Equal(
            new SecretScanningAlert(2, "Secret type 2", new Uri("https://github.com/OrgRootName/repo13/security/secret-scanning/2"), new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)),
            exb.SecretScanningAlerts.Single(a => a.Number == 2));
        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, history.DeltaSinceYesterday(Signal.Secrets.Includes));
    }

    [Fact]
    public async Task ReadSide_BeforeAnyHarvest_ShowsNoHarvest()
    {
        var store = new SqliteSnapshotStore(_database.Path);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Null(snapshot.LastHarvestedAt);
        Assert.Equal(0, snapshot.Total(Signal.OpenPrs));
    }

    [Fact]
    public async Task DailyCounts_HarvestsAcrossDateChange_TodayOverwrittenPastDayFrozenAndDeltaVersusYesterday()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13", "repo35");
        _gitHub.SetOpenPrs("repo35", 7);
        _gitHub.SetOpenPrs("repo13", 41, 42);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetOpenPrs("repo13", 41, 42, 43);
        _clock.Advance(TimeSpan.FromHours(2));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetOpenPrs("repo13", 41, 42, 43, 44, 45);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetOpenPrs("repo13", 41);
        _clock.Advance(TimeSpan.FromMinutes(5));

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        var today = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        Assert.Equal(today, history.LatestDay);
        Assert.Equal(4, history.Total(today.AddDays(-1), IsOpenPr));
        Assert.Equal(2, history.Total(today, IsOpenPr));
        Assert.Equal(-2, history.DeltaSinceYesterday(IsOpenPr));
        Assert.Equal(-2, history.DeltaSinceYesterday(c => IsOpenPr(c) && c.Repo.Name == "repo13"));
        Assert.Equal(0, history.DeltaSinceYesterday(c => IsOpenPr(c) && c.Repo.Name == "repo35"));
    }

    [Fact]
    public async Task DailyCounts_DependabotAndMalware_DeltaVersusYesterdayPerSeverityAndForMalware()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13");
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High), (3, Severity.High), (4, Severity.Low), (5, Severity.Low));
        _gitHub.SetMalwareAlerts("repo13", 6);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(3, history.DeltaSinceYesterday(Signal.Dependabot.Includes));
        Assert.Equal(0, history.DeltaSinceYesterday(c => c.Family == CountFamily.Dependabot && c.Level == "Critical"));
        Assert.Equal(2, history.DeltaSinceYesterday(c => c.Family == CountFamily.Dependabot && c.Level == "Low"));
        Assert.Equal(1, history.DeltaSinceYesterday(Signal.Malware.Includes));
    }

    [Fact]
    public async Task DailyCounts_NoHarvestYesterday_DeltaIsUnknown()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        _gitHub.SetOpenPrs("repo13", 41);

        await CreateHarvester(store, "repo13").HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Null(history.DeltaSinceYesterday(IsOpenPr));
    }

    [Fact]
    public async Task DailyCounts_OlderThanRetention_PurgedOnlyAfterSuccessfulHarvest()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, historyRetentionDays: 30, "repo13");
        var firstDay = DateOnly.FromDateTime(_harvestTime.UtcDateTime);
        _gitHub.SetOpenPrs("repo13", 41);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(30));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        var atRetentionLimit = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetFailure("repo13");
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        var afterFailedHarvest = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        _gitHub.SetOpenPrs("repo13", 41);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var afterSuccessfulHarvest = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, atRetentionLimit.Total(firstDay, IsOpenPr));
        Assert.Equal(1, afterFailedHarvest.Total(firstDay, IsOpenPr));
        Assert.Null(afterSuccessfulHarvest.Total(firstDay, IsOpenPr));
        Assert.Equal(1, afterSuccessfulHarvest.Total(firstDay.AddDays(30), IsOpenPr));
    }

    [Fact]
    public async Task DailyCounts_HarvestWhereOnlySomeReposFail_StillPurgesAndFailedRepoKeepsNoRowForToday()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, historyRetentionDays: 30, "repo13", "repo35");
        var firstDay = DateOnly.FromDateTime(_harvestTime.UtcDateTime);
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetOpenPrs("repo35", 7);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(31));
        _gitHub.SetFailure("repo13");

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Null(history.Total(firstDay, IsOpenPr));
        Assert.Equal(1, history.Total(firstDay.AddDays(31), IsOpenPr));
    }

    [Fact]
    public async Task DailyCounts_FamilyNotEnabledOrRepoFailedToday_ExcludedFromDeltaRatherThanCountedAsADrop()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13", "repo35", "repo1-flaky");
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.Error), (2, CodeQualityLevel.Error));
        _gitHub.SetCodeQualityAlerts("repo35", (3, CodeQualityLevel.Error));
        _gitHub.SetCodeQualityAlerts("repo1-flaky", (4, CodeQualityLevel.Error), (5, CodeQualityLevel.Error));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetNotEnabled("repo13", CountFamily.CodeQuality);
        _gitHub.SetCodeQualityAlerts("repo35", (3, CodeQualityLevel.Error), (6, CodeQualityLevel.Error));
        _gitHub.SetFailure("repo1-flaky");

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, history.DeltaSinceYesterday(c => c.Family == CountFamily.CodeQuality && c.Level == "Error"));
        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(4, snapshot.CodeQualityCount(CodeQualityLevel.Error));
        Assert.Empty(snapshot.Repos.Single(r => r.Repo.Name == "repo13").CodeQualityAlerts);
    }

    [Fact]
    public async Task Harvest_OpenPrs_GroupedByAuthorStoredAndCountedPerGroup_TotalCountsEveryGroup()
    {
        _gitHub.SetOpenPrsBy(
            "repo13",
            (1, "dependabot[bot]", true),
            (2, "evergreen-for-dependabot[bot]", true),
            (3, "security-vulnerability-review[bot]", true),
            (4, "repo-governance-scanner[bot]", true),
            (5, "a-person", false));
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, "repo13").HarvestAsync(TestContext.Current.CancellationToken);

        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        var exb = Assert.Single(snapshot.Repos);
        Assert.Equal(
            [PrGroup.Dependabot, PrGroup.Dependabot, PrGroup.AiGarage, PrGroup.OtherAutomation, PrGroup.Human],
            exb.OpenPrs.Select(p => p.Group));
        Assert.Equal("security-vulnerability-review[bot]", exb.OpenPrs.Single(p => p.Number == 3).Author);
        Assert.Equal(5, snapshot.Total(Signal.OpenPrs));
        Assert.Equal("Dependabot 2 · AI Garage 1 · Other automation 1 · Human 1", snapshot.Breakdown(Signal.OpenPrs));
        var history = await store.GetDailyCountsAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, history.Total(history.LatestDay!.Value, c => IsOpenPr(c) && c.Level == nameof(PrGroup.AiGarage)));
    }

    [Fact]
    public async Task OpenPrs_InADatabaseFromBeforePrGroups_ReadAsHumanUntilTheNextHarvestAddsTheColumns()
    {
        _gitHub.SetOpenPrsBy("repo13", (1, "dependabot[bot]", true));
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, "repo13");
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        await using (var connection = new Microsoft.Data.Sqlite.SqliteConnection($"Data Source={_database.Path};Pooling=False"))
        {
            await connection.OpenAsync(TestContext.Current.CancellationToken);
            await using var command = connection.CreateCommand();
            command.CommandText = "ALTER TABLE open_pr DROP COLUMN author; ALTER TABLE open_pr DROP COLUMN pr_group;";
            await command.ExecuteNonQueryAsync(TestContext.Current.CancellationToken);
        }

        var beforeHarvest = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        var afterHarvest = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);

        Assert.Equal(PrGroup.Human, Assert.Single(Assert.Single(beforeHarvest.Repos).OpenPrs).Group);
        Assert.Equal(PrGroup.Dependabot, Assert.Single(Assert.Single(afterHarvest.Repos).OpenPrs).Group);
    }

    private static bool IsOpenPr(DailyCount count) => count.Family == CountFamily.OpenPr;

    private Harvester CreateHarvester(ISnapshotStore store, params string[] watchedRepos) =>
        CreateHarvester(store, new SharedSettings().HistoryRetentionDays, watchedRepos);

    private Harvester CreateHarvester(ISnapshotStore store, int historyRetentionDays, params string[] watchedRepos)
    {
        var settings = new SharedSettings { HistoryRetentionDays = historyRetentionDays };
        foreach (var repo in watchedRepos)
        {
            settings.GitHub.WatchedRepos.Add(repo);
        }

        return new Harvester(_gitHub, store, Options.Create(settings), _clock);
    }
}
