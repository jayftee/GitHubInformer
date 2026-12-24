using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class HeatmapTests : IDisposable
{
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_harvestTime);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Rows_AreReposWithDataSortedByEachColumnInDisplayOrderDescendingThenByName()
    {
        _gitHub.SetSecretScanningAlerts("repo15", 1);
        _gitHub.SetDependabotAlerts("repo3", (2, Severity.High), (3, Severity.High));
        _gitHub.SetCodeQualityAlerts("repo3", (4, CodeQualityLevel.High));
        _gitHub.SetDependabotAlerts("repo28", (5, Severity.High));
        _gitHub.SetCodeQualityAlerts("repo28", (6, CodeQualityLevel.Critical));
        _gitHub.SetDependabotAlerts("repo4", (7, Severity.High));
        _gitHub.SetCodeQualityAlerts("repo4", (8, CodeQualityLevel.High), (9, CodeQualityLevel.High));
        _gitHub.SetCodeQualityAlerts("repo2", (10, CodeQualityLevel.High), (11, CodeQualityLevel.High), (12, CodeQualityLevel.High));
        _gitHub.SetNotEnabled("repo1-noscan", CountFamily.SecretScanning);
        _gitHub.SetFailure("repo1-nodata");
        var settings = Settings("repo1-noscan", "repo1-b", "repo1-a", "repo2", "repo4", "repo28", "repo3", "repo15", "repo1-nodata");
        await HarvestAsync(settings);

        var heatmap = await ReadAsync(settings);

        // Secrets outranks every later column; a tie (Vulnerability high 1) is decided by the next column (Code quality
        // critical); clean repos are alphabetical; a Not enabled cell sorts below zero.
        Assert.Equal(
            ["repo15", "repo3", "repo28", "repo4", "repo2", "repo1-a", "repo1-b", "repo1-noscan"],
            heatmap.Rows.Select(r => r.Repo.Name));
    }

    [Fact]
    public async Task Cells_CountEachColumnPerRepoWithNotEnabledShownAsNoCount()
    {
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High), (3, Severity.High), (4, Severity.Low));
        _gitHub.SetMalwareAlerts("repo13", 5);
        _gitHub.SetCodeQualityAlerts("repo13", (6, CodeQualityLevel.Critical), (7, CodeQualityLevel.High), (8, CodeQualityLevel.Error), (9, CodeQualityLevel.Note));
        _gitHub.SetOpenPrs("repo13", 10, 11);
        _gitHub.SetNotEnabled("repo13", CountFamily.SecretScanning);
        var settings = Settings("repo13");
        await HarvestAsync(settings);

        var heatmap = await ReadAsync(settings);

        Assert.Equal(
            [
                "Malware", "Secrets",
                "Vulnerability\ncritical", "Vulnerability\nhigh", "Vulnerability\nmedium", "Vulnerability\nlow",
                "Code quality\ncritical", "Code quality\nhigh", "Code quality\nmedium", "Code quality\nlow", "Code quality\nerror", "Code quality\nwarning", "Code quality\nnote",
                "Open PRs\nDependabot", "Open PRs\nAI Garage", "Open PRs\nother automation", "Open PRs\nhuman",
            ],
            heatmap.Columns.Select(c => c.Label));
        Assert.Equal(
            [false, false, false, true, true, true, false, true, true, true, true, false, false, false, false, false, false],
            heatmap.Columns.Select(c => c.IsScaled));
        Assert.Equal([1, null, 1, 2, 0, 1, 1, 1, 0, 0, 1, 0, 1, 0, 0, 0, 2], Assert.Single(heatmap.Rows).Cells.Select(c => c.Count));
    }

    [Fact]
    public async Task Rows_TieOnCriticalAndHigh_IsBrokenByMediumErrorAndHumanPrs()
    {
        _gitHub.SetDependabotAlerts("repo1-a", (1, Severity.High));
        _gitHub.SetDependabotAlerts("repo1-b", (2, Severity.High), (3, Severity.Medium));
        _gitHub.SetDependabotAlerts("repo1-c", (4, Severity.High));
        _gitHub.SetOpenPrs("repo1-c", 5);
        _gitHub.SetDependabotAlerts("repo1-d", (6, Severity.High));
        _gitHub.SetCodeQualityAlerts("repo1-d", (7, CodeQualityLevel.Error));
        var settings = Settings("repo1-a", "repo1-b", "repo1-c", "repo1-d");
        await HarvestAsync(settings);

        var heatmap = await ReadAsync(settings);

        // Equal on Vulnerability high 1: Medium, then Code quality error, then human PRs break the tie, in column order.
        Assert.Equal(["repo1-b", "repo1-d", "repo1-c", "repo1-a"], heatmap.Rows.Select(r => r.Repo.Name));
    }

    [Fact]
    public async Task Rows_RepoFailingSinceItsLastGoodHarvest_IsStaleWithItsError()
    {
        _gitHub.SetOpenPrs("repo13", 1);
        _gitHub.SetOpenPrs("repo35", 2);
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);
        _clock.Advance(TimeSpan.FromMinutes(5));
        _gitHub.SetFailure("repo13");
        await HarvestAsync(settings);

        var heatmap = await ReadAsync(settings);

        var exb = heatmap.Rows.Single(r => r.Repo.Name == "repo13");
        Assert.True(exb.IsStale);
        Assert.Equal(_harvestTime, exb.LastHarvestedAt);
        Assert.Equal("repo13 is unreachable.", exb.Failure?.Error);
        Assert.Equal([0, 0, 0, 1], exb.Cells.Where(c => c.Column.Family == Signal.OpenPrs).Select(c => c.Count));
        Assert.False(heatmap.Rows.Single(r => r.Repo.Name == "repo35").IsStale);
    }

    [Fact]
    public async Task Intensity_ScaledColumnsRelativeToTheirMaximum_FlatColumnsFullForAnyNonZeroCount()
    {
        _gitHub.SetDependabotAlerts("repo1-a", (1, Severity.Low), (2, Severity.Low), (3, Severity.Low), (4, Severity.Low));
        _gitHub.SetDependabotAlerts("repo1-b", (5, Severity.Low), (6, Severity.Low));
        _gitHub.SetDependabotAlerts("repo1-c", (8, Severity.Critical));
        _gitHub.SetOpenPrsBy("repo1-c", (7, "dependabot[bot]", true), (10, "a-person", false));
        var settings = Settings("repo1-a", "repo1-b", "repo1-c");
        await HarvestAsync(settings);

        var rows = (await ReadAsync(settings)).Rows.OrderBy(r => r.Repo.Name, StringComparer.Ordinal).ToList();

        // Scaled: lowest non-zero step 18%, the column maximum 100%: 18 + 82 × count ÷ max. Flat: 100% for any non-zero count.
        Assert.Equal([100, 59, 0], rows.Select(r => Intensity(r, "vuln-low")));
        Assert.Equal([0, 0, 100], rows.Select(r => Intensity(r, "vuln-critical")));
        Assert.Equal([0, 0, 100], rows.Select(r => Intensity(r, "open-prs-dependabot")));
        Assert.Equal([0, 0, 100], rows.Select(r => Intensity(r, "open-prs-human")));
    }

    [Fact]
    public async Task CellLink_OpensDrillDownForThatRepoFamilyAndLevelKeepingDisplay()
    {
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical));
        _gitHub.SetOpenPrs("repo35", 2);
        var settings = Settings("repo13", "repo35");
        await HarvestAsync(settings);
        var query = new DashboardQuery(RepoFilter.All, Tv: true);

        var exb = (await ReadAsync(settings)).Rows.Single(r => r.Repo.Name == "repo13");

        Assert.Equal(
            [
                "alerts?repos=repo13&family=malware&display=tv",
                "alerts?repos=repo13&family=secrets&display=tv",
                "alerts?repos=repo13&family=dependabot&level=Critical&display=tv",
                "alerts?repos=repo13&family=dependabot&level=High&display=tv",
                "alerts?repos=repo13&family=dependabot&level=Medium&display=tv",
                "alerts?repos=repo13&family=dependabot&level=Low&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Critical&display=tv",
                "alerts?repos=repo13&family=code-quality&level=High&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Medium&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Low&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Error&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Warning&display=tv",
                "alerts?repos=repo13&family=code-quality&level=Note&display=tv",
                "alerts?repos=repo13&family=open-prs&level=Dependabot&display=tv",
                "alerts?repos=repo13&family=open-prs&level=AiGarage&display=tv",
                "alerts?repos=repo13&family=open-prs&level=OtherAutomation&display=tv",
                "alerts?repos=repo13&family=open-prs&level=Human&display=tv",
            ],
            exb.Cells.Select(c => exb.Href(query, c)));
    }

    [Fact]
    public async Task Rows_OnlyReposTheFilterKeeps()
    {
        _gitHub.SetOpenPrs("repo13", 1);
        _gitHub.SetOpenPrs("repo35", 2);
        _gitHub.SetOpenPrs("repo1-web", 3);
        var settings = Settings("repo13", "repo35", "repo1-web");
        await HarvestAsync(settings);
        var filter = RepoFilter.Parse(["repo1-web", "repo13"], settings.GitHub.WatchedRepos.Select(n => new WatchedRepo(n)));

        var heatmap = await ReadAsync(settings, filter);

        Assert.Equal(["repo13", "repo1-web"], heatmap.Rows.Select(r => r.Repo.Name));
    }

    private static int Intensity(HeatmapRow row, string columnKey) => row.Cells.Single(c => c.Column.Key == columnKey).Intensity;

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

    private async Task<Heatmap> ReadAsync(SharedSettings settings, RepoFilter? filter = null)
    {
        var snapshot = await new SqliteSnapshotStore(_database.Path).GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        return Heatmap.From(SnapshotCounts.From(snapshot, settings, _clock.GetUtcNow(), filter));
    }
}
