using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class DrillDownTests : IDisposable
{
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_harvestTime);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Dependabot_CountsEverySeverityPerRepoWithTotal()
    {
        _gitHub.SetOpenPrs("repo13");
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.Low), (3, Severity.Low));
        _gitHub.SetOpenPrs("repo35");
        _gitHub.SetDependabotAlerts("repo35", (4, Severity.Medium));
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.Dependabot);

        Assert.Equal(["Critical", "High", "Medium", "Low"], drillDown.Levels);
        var exb = drillDown.Rows.Single(r => r.Repo.Name == "repo13");
        Assert.Equal([1, 0, 0, 2], exb.Counts);
        Assert.Equal(3, exb.Total);
        Assert.Equal(RepoState.Current, exb.State);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
    }

    [Fact]
    public async Task CodeQuality_ListsItemsMostSevereFirstLinkingToGitHub()
    {
        _gitHub.SetOpenPrs("repo13");
        _gitHub.SetCodeQualityAlerts("repo13", (7, CodeQualityLevel.Note), (3, CodeQualityLevel.Error), (5, CodeQualityLevel.Critical));
        var settings = Settings("repo13");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.CodeQuality);

        Assert.Equal(["Critical", "High", "Medium", "Low", "Error", "Warning", "Note"], drillDown.Levels);
        Assert.Equal([1, 0, 0, 0, 1, 0, 1], Assert.Single(drillDown.Rows).Counts);
        Assert.Equal(["Critical", "Error", "Note"], drillDown.Items.Select(i => i.Level));
        var critical = drillDown.Items[0];
        Assert.Equal(5, critical.Number);
        Assert.Equal("repo13", critical.Repo.Name);
        Assert.Equal(new Uri("https://github.com/OrgRootName/repo13/security/code-scanning/5"), critical.HtmlUrl);
    }

    [Fact]
    public async Task CodeQuality_NotEnabledOnRepo_RowIsNotEnabledWithNoCountsAndFailureShown()
    {
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.Error));
        _gitHub.SetCodeQualityAlerts("repo35", (2, CodeQualityLevel.Error));
        _gitHub.SetNotEnabled("repo35", CountFamily.CodeQuality);
        _gitHub.SetFailure("repo1-typo", new HttpRequestException("404 Not Found"));
        var settings = Settings("repo13", "repo35", "repo1-typo");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.CodeQuality);

        var skills = drillDown.Rows.Single(r => r.Repo.Name == "repo35");
        Assert.True(skills.NotEnabled);
        Assert.Empty(skills.Counts);
        Assert.False(drillDown.Rows.Single(r => r.Repo.Name == "repo13").NotEnabled);
        Assert.Equal("404 Not Found", drillDown.Rows.Single(r => r.Repo.Name == "repo1-typo").Failure?.Error);
        Assert.Equal([1], drillDown.Items.Select(i => i.Number));
    }

    [Fact]
    public async Task Level_NarrowsItemsButKeepsEveryLevelInTheTable()
    {
        _gitHub.SetOpenPrs("repo13");
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High), (3, Severity.High));
        var settings = Settings("repo13");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.Dependabot, ["high"]);

        Assert.Equal(["High"], drillDown.SelectedLevels);
        Assert.Equal([2, 3], drillDown.Items.Select(i => i.Number));
        Assert.Equal([1, 2, 0, 0], Assert.Single(drillDown.Rows).Counts);
    }

    [Fact]
    public async Task SeveralLevels_NarrowItemsToAnyOfThemInLevelOrder_IgnoringUnknownOnes()
    {
        _gitHub.SetOpenPrs("repo13");
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.Critical), (2, CodeQualityLevel.High), (3, CodeQualityLevel.Error), (4, CodeQualityLevel.Medium));
        var settings = Settings("repo13");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.CodeQuality, ["high", "Critical", "bogus"]);

        Assert.Equal(["Critical", "High"], drillDown.SelectedLevels);
        Assert.Equal([1, 2], drillDown.Items.Select(i => i.Number));
        Assert.Equal([1, 1, 1, 0, 1, 0, 0], Assert.Single(drillDown.Rows).Counts);
    }

    [Fact]
    public void DashboardQuery_ParsedWithSeveralLevels_KeepsTheSignalsLevelsInOrderAndRepeatsTheLevelKey()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };

        var query = DashboardQuery.Parse(["repo13"], watched, "code-quality", ["High", "critical", "nope"], display: null);

        Assert.Equal(Signal.CodeQuality, query.Family);
        Assert.Equal(["Critical", "High"], query.Levels);
        Assert.Equal("alerts?repos=repo13&family=code-quality&level=Critical&level=High", query.Href("alerts"));
    }

    [Fact]
    public void DashboardQuery_ParsedWithLevelsButNoKnownSignal_DropsTheLevels()
    {
        var query = DashboardQuery.Parse(null, [], "nope", ["High"], display: "TV");

        Assert.Null(query.Family);
        Assert.Empty(query.Levels);
        Assert.Equal("./?display=tv", query.OverviewHref());
    }

    [Fact]
    public async Task RepoFilter_KeepsOnlySelectedReposInRowsAndItems()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetOpenPrs("repo35", 7, 8);
        var settings = Settings("repo13", "repo35", "repo1-tools");
        await HarvestAsync(settings);

        var drillDown = await ReadAsync(settings, Signal.OpenPrs, null, "repo35");

        Assert.Equal([0, 0, 0, 2], Assert.Single(drillDown.Rows).Counts);
        Assert.Equal([7, 8], drillDown.Items.Select(i => i.Number));
    }

    [Fact]
    public async Task Rows_ShowNoDataYetAndStaleReposWithTheirOwnTime()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetSecretScanningAlerts("repo13", 1);
        _gitHub.SetOpenPrs("repo35");
        await HarvestAsync(Settings("repo13", "repo35"));
        _clock.Advance(TimeSpan.FromMinutes(5));
        await HarvestAsync(Settings("repo35"));
        var settings = Settings("repo13", "repo35", "repo1-new");

        var drillDown = await ReadAsync(settings, Signal.Secrets);

        var exb = drillDown.Rows.Single(r => r.Repo.Name == "repo13");
        Assert.Equal(RepoState.Stale, exb.State);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
        Assert.Equal([1], exb.Counts);
        var newRepo = drillDown.Rows.Single(r => r.Repo.Name == "repo1-new");
        Assert.Equal(RepoState.NoDataYet, newRepo.State);
        Assert.Null(newRepo.LastHarvestedAt);
    }

    [Fact]
    public void DashboardQuery_FamilyAndLevel_LinkCarriesThemAfterRepos()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo13"], watched)) { Family = Signal.CodeQuality, Levels = ["Error"] };

        Assert.Equal("alerts?repos=repo13&family=code-quality&level=Error", query.Href("alerts"));
    }

    [Fact]
    public void DashboardQuery_OnADrillDown_LinksToOtherFamiliesAndOverviewKeepOnlyTheRepoFilter()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo1-tools"], watched)) { Family = Signal.CodeQuality, Levels = ["Error"] };

        Assert.Equal("alerts?repos=repo1-tools&family=malware", query.DrillDownHref(Signal.Malware));
        Assert.Equal("alerts?repos=repo1-tools&family=dependabot&level=High", query.DrillDownHref(Signal.Dependabot, "High"));
        Assert.Equal("./?repos=repo1-tools", query.OverviewHref());
    }

    [Fact]
    public void DashboardQuery_HomeHref_KeepsTheRepoFilterAndTvModeButDropsPageState()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo1-tools"], watched), Tv: true)
        {
            Family = Signal.CodeQuality,
            Levels = ["Error"],
            ActivityPeriod = PeriodKind.LastWeek,
        };

        Assert.Equal("./?repos=repo1-tools&display=tv", query.HomeHref());
    }

    [Fact]
    public void DashboardQuery_OpenExportHref_KeepsOnlyTheRepoFilter()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo1-tools"], watched), Tv: true) { Family = Signal.CodeQuality, Levels = ["Error"] };

        Assert.Equal("export/open?repos=repo1-tools", query.OpenExportHref());
        Assert.Equal("export/open", new DashboardQuery(RepoFilter.All).OpenExportHref());
    }

    [Fact]
    public void DashboardQuery_ActivityExportHref_KeepsOnlyTheRepoFilterAndPeriod()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo1-tools"], watched), Tv: true) { ActivityPeriod = PeriodKind.LastWeek };

        Assert.Equal("export/activity?repos=repo1-tools&period=last-week", query.ActivityExportHref());
        Assert.Equal("export/activity", new DashboardQuery(RepoFilter.All).ActivityExportHref());
    }

    [Fact]
    public void DashboardQuery_InTvMode_DrillDownAndOverviewLinksStayInTvMode()
    {
        var query = new DashboardQuery(RepoFilter.All, Tv: true);

        Assert.Equal("alerts?family=secrets&display=tv", query.DrillDownHref(Signal.Secrets));
        Assert.Equal("./?display=tv", (query with { Family = Signal.Secrets }).OverviewHref());
    }

    [Fact]
    public void DashboardQuery_TvToggle_LinksToTheSamePageWithTvModeFlippedAndTheRestKept()
    {
        var watched = new[] { new WatchedRepo("repo13"), new WatchedRepo("repo1-tools") };
        var query = new DashboardQuery(RepoFilter.Parse(["repo1-tools"], watched)) { Family = Signal.CodeQuality, Levels = ["Error"] };

        Assert.Equal("alerts?repos=repo1-tools&family=code-quality&level=Error&display=tv", query.TvToggleHref("alerts"));
        Assert.Equal("alerts?repos=repo1-tools&family=code-quality&level=Error", (query with { Tv = true }).TvToggleHref("alerts"));
        Assert.Equal("./?display=tv", new DashboardQuery(RepoFilter.All).TvToggleHref(string.Empty));
        Assert.Equal("./", new DashboardQuery(RepoFilter.All, Tv: true).TvToggleHref(string.Empty));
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

    private async Task<DrillDown> ReadAsync(SharedSettings settings, Signal family, string[]? levels = null, params string[] repos)
    {
        var filter = RepoFilter.Parse(repos, settings.GitHub.WatchedRepos.Select(r => new WatchedRepo(r)));
        var snapshot = await new SqliteSnapshotStore(_database.Path).GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        return DrillDown.From(snapshot, settings, filter, family, levels, _clock.GetUtcNow());
    }
}
