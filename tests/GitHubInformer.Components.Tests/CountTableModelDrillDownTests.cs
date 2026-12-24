using GitHubInformer.Core;

namespace GitHubInformer.Components.Tests;

public class CountTableModelDrillDownTests
{
    private static readonly DateTimeOffset _harvested = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);
    private static readonly DashboardQuery _allRepos = new(RepoFilter.All);

    [Fact]
    public void MultiLevelFamilyHasOneLinkedColumnPerLevelWithTheSelectedLevelsEmphasized()
    {
        var drillDown = new DrillDown(Signal.Dependabot, ["High"], [], []);
        var query = new DashboardQuery(RepoFilter.All) { Family = Signal.Dependabot, Levels = ["High"] };

        var model = CountTableModel.ForDrillDown(drillDown, query);

        Assert.Equal(["Critical", "High", "Medium", "Low"], model.Columns.Select(c => c.Level));
        Assert.All(model.Columns, c => Assert.Same(Signal.Dependabot, c.Family));
        Assert.Equal(
            ["alerts?family=dependabot&level=Critical", "alerts?family=dependabot&level=High", "alerts?family=dependabot&level=Medium", "alerts?family=dependabot&level=Low"],
            model.Columns.Select(c => c.Href));
        Assert.Equal([false, true, false, false], model.Columns.Select(c => c.Emphasized));
    }

    [Fact]
    public void SingleLevelFamilyHasOneOpenColumnAndNothingEmphasizedWithoutSelectedLevels()
    {
        var drillDown = new DrillDown(Signal.Secrets, [], [], []);

        var model = CountTableModel.ForDrillDown(drillDown, _allRepos);

        var column = Assert.Single(model.Columns);
        Assert.Equal("Open", column.LevelLabel);
        Assert.Equal("alerts?family=secrets&level=All", column.Href);
        Assert.False(column.Emphasized);
    }

    [Fact]
    public void ColumnLinksKeepTheRepoFilterAndTvMode()
    {
        var watched = new[] { new WatchedRepo("org/a"), new WatchedRepo("org/b") };
        var query = new DashboardQuery(RepoFilter.Parse(["org/b"], watched), Tv: true);

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Malware, [], [], []), query);

        Assert.Equal("alerts?repos=org%2Fb&family=malware&level=All&display=tv", Assert.Single(model.Columns).Href);
    }

    [Fact]
    public void TableShowsRowTotalsLastHarvestedAndADotForZero()
    {
        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Dependabot, [], [], []), _allRepos);

        Assert.True(model.ShowRowTotal);
        Assert.True(model.ShowLastHarvested);
        Assert.Equal("·", model.FormatCount(0));
        Assert.Equal("1,234", model.FormatCount(1234));
    }

    [Fact]
    public void CurrentRepoRowHasACellPerLevelAndTheirTotal()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.Current, _harvested, [1, 0, 3, 2]);

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Dependabot, [], [row], []), _allRepos);

        var shown = Assert.Single(model.Rows);
        Assert.Equal("org/a", shown.Label);
        Assert.Equal([1, 0, 3, 2], shown.Cells.Select(c => c.Count));
        Assert.Equal(6, shown.RowTotal);
        Assert.Equal(RepoState.Current, shown.State);
        Assert.Equal(_harvested, shown.LastHarvestedAt);
        Assert.Null(shown.StaleReason);
        Assert.Null(shown.Note);
    }

    [Fact]
    public void NotEnabledRowSpellsItOutInsteadOfCountsOrATotal()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.Current, _harvested, []) { NotEnabled = true };

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.CodeQuality, [], [row], []), _allRepos);

        var shown = Assert.Single(model.Rows);
        Assert.Empty(shown.Cells);
        Assert.Null(shown.RowTotal);
        Assert.Equal("— Code Quality not enabled on this repo", shown.Note);
        Assert.Equal(_harvested, shown.LastHarvestedAt);
    }

    [Fact]
    public void NoDataYetRowSaysSoWithoutATotal()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.NoDataYet, null, []);

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Dependabot, [], [row], []), _allRepos);

        var shown = Assert.Single(model.Rows);
        Assert.Equal(RepoState.NoDataYet, shown.State);
        Assert.Empty(shown.Cells);
        Assert.Null(shown.RowTotal);
        Assert.Equal("No data yet", shown.Note);
        Assert.Null(shown.LastHarvestedAt);
        Assert.Null(shown.StaleReason);
    }

    [Fact]
    public void NoDataYetRowAfterAFailedHarvestGivesTheError()
    {
        var failure = new RepoFailure(_harvested, "403 Forbidden");
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.NoDataYet, null, []) { Failure = failure };

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Dependabot, [], [row], []), _allRepos);

        var shown = Assert.Single(model.Rows);
        Assert.Equal("No data yet: 403 Forbidden", shown.Note);
        Assert.Equal("403 Forbidden", shown.StaleReason);
        Assert.Null(shown.RowTotal);
    }

    [Fact]
    public void StaleRowKeepsItsCountsAndTotalAndGivesTheReason()
    {
        var failure = new RepoFailure(_harvested.AddHours(4), "timeout");
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.Stale, _harvested, [5]) { Failure = failure };

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.OpenPrs, [], [row], []), _allRepos);

        var shown = Assert.Single(model.Rows);
        Assert.Equal(RepoState.Stale, shown.State);
        Assert.Equal([5], shown.Cells.Select(c => c.Count));
        Assert.Equal(5, shown.RowTotal);
        Assert.Equal("timeout", shown.StaleReason);
        Assert.Null(shown.Note);
    }

    [Fact]
    public void RowsKeepTheDrillDownOrderWithNoTotalsRow()
    {
        var rows = new[]
        {
            new DrillDownRow(new WatchedRepo("org/b"), RepoState.Current, _harvested, [2]),
            new DrillDownRow(new WatchedRepo("org/a"), RepoState.NoDataYet, null, []),
            new DrillDownRow(new WatchedRepo("org/c"), RepoState.Current, _harvested, []) { NotEnabled = true },
        };

        var model = CountTableModel.ForDrillDown(new DrillDown(Signal.Secrets, [], rows, []), _allRepos);

        Assert.Equal(["org/b", "org/a", "org/c"], model.Rows.Select(r => r.Label));
        Assert.Equal([2, null, null], model.Rows.Select(r => r.RowTotal));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var drillDown = new DrillDown(Signal.Secrets, [], [], []);

        Assert.Throws<ArgumentNullException>(() => CountTableModel.ForDrillDown(null!, _allRepos));
        Assert.Throws<ArgumentNullException>(() => CountTableModel.ForDrillDown(drillDown, null!));
    }
}
