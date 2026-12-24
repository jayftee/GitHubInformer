using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class RepoFilterTests : IDisposable
{
    private static readonly string[] _watchedRepos = ["repo13", "repo35", "repo1-tools"];

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 12, 19, 14, 30, 0, TimeSpan.Zero));

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task DashboardView_FilteredToSomeRepos_EveryTotalCountsOnlyThoseRepos()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42, 43);
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical));
        _gitHub.SetOpenPrs("repo35", 7);
        _gitHub.SetMalwareAlerts("repo35", 8);
        _gitHub.SetOpenPrs("repo1-tools", 9, 10);
        _gitHub.SetDependabotAlerts("repo1-tools", (11, Severity.High), (12, Severity.High));
        var store = await HarvestAsync();

        var view = await store.ReadDashboardViewAsync(Filter("repo13", "repo35"), TestContext.Current.CancellationToken);

        Assert.Equal(4, view.Snapshot.Repos.Sum(r => r.OpenPrCount));
        Assert.Equal(1, view.Snapshot.Total(Signal.Dependabot));
        Assert.Equal(1, view.Snapshot.Total(Signal.Malware));
        Assert.Equal(["repo13", "repo35"], view.Snapshot.Repos.Select(r => r.Repo.Name).Order());
    }

    [Fact]
    public async Task DashboardView_FilteredToSomeRepos_DeltasCompareOnlyThoseRepos()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetOpenPrs("repo1-tools", 9);
        await HarvestAsync();
        _clock.Advance(TimeSpan.FromDays(1));
        _gitHub.SetOpenPrs("repo13", 41, 42, 43);
        _gitHub.SetOpenPrs("repo1-tools");
        var store = await HarvestAsync();

        var view = await store.ReadDashboardViewAsync(Filter("repo13"), TestContext.Current.CancellationToken);

        Assert.Equal(2, view.History.DeltaSinceYesterday(c => c.Family == CountFamily.OpenPr));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("not-a-watched-repo")]
    public async Task DashboardView_NoKnownRepoInTheUrl_ShowsAllWatchedRepos(string? repo)
    {
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetOpenPrs("repo1-tools", 9, 10);
        var store = await HarvestAsync();

        var view = await store.ReadDashboardViewAsync(repo is null ? Filter() : Filter(repo), TestContext.Current.CancellationToken);

        Assert.True(view.Filter.IsAll);
        Assert.Equal(3, view.Snapshot.Repos.Sum(r => r.OpenPrCount));
    }

    [Fact]
    public void DashboardQuery_SomeRepos_LinkRepeatsReposInConfigurationOrder()
    {
        var query = new DashboardQuery(Filter("repo1-tools", "repo13"));

        Assert.Equal("alerts?repos=repo13&repos=repo1-tools", query.Href("alerts"));
    }

    [Fact]
    public void DashboardQuery_AllRepos_LinkHasNoRepos()
    {
        var query = new DashboardQuery(Filter());

        Assert.Equal("alerts", query.Href("alerts"));
    }

    [Fact]
    public void DashboardQuery_Tv_LinkKeepsDisplayTvAfterRepos()
    {
        var query = new DashboardQuery(Filter("repo13"), Tv: true);

        Assert.Equal("?repos=repo13&display=tv", query.Href(string.Empty));
    }

    [Theory]
    [InlineData("tv", true)]
    [InlineData("TV", true)]
    [InlineData("desk", false)]
    [InlineData(null, false)]
    public void DashboardQuery_IsTvDisplay_ReadsTheDisplayValue(string? display, bool expected) =>
        Assert.Equal(expected, DashboardQuery.IsTvDisplay(display));

    [Fact]
    public void DashboardQuery_ActivityLinks_KeepReposPeriodAndTvButOverviewDropsTheActivityState()
    {
        var query = DashboardQuery.Parse(["repo13"], _watchedRepos.Select(r => new WatchedRepo(r)), "malware", null, "tv", "last-week");

        Assert.Equal("activity?repos=repo13&period=last-week&display=tv", query.ActivityHref());
        Assert.Equal(
            "activity?repos=repo13&period=last-week&display=tv&feed-repo=repo13&feed-column=merged-Human#feed",
            query.ActivityHref("repo13", "merged-Human"));
        Assert.Equal("./?repos=repo13&display=tv", query.OverviewHref());
    }

    [Theory]
    [InlineData("next-year")]
    [InlineData(null)]
    public void DashboardQuery_UnknownPeriod_LeftOutSoTheActivityPageShowsToday(string? period)
    {
        var query = DashboardQuery.Parse(null, [], null, null, null, period);

        Assert.Null(query.ActivityPeriod);
        Assert.Equal("activity", query.ActivityHref());
    }

    private static RepoFilter Filter(params string[] repos) => RepoFilter.Parse(repos, _watchedRepos.Select(r => new WatchedRepo(r)));

    private async Task<SqliteSnapshotStore> HarvestAsync()
    {
        var settings = new SharedSettings();
        foreach (var repo in _watchedRepos)
        {
            settings.GitHub.WatchedRepos.Add(repo);
        }

        var store = new SqliteSnapshotStore(_database.Path);
        await new Harvester(_gitHub, store, Options.Create(settings), _clock).HarvestAsync(TestContext.Current.CancellationToken);
        return store;
    }
}
