using GitHubInformer.Core;

namespace GitHubInformer.Components.Tests;

public class CountTableTests
{
    private static readonly DateTimeOffset _harvested = new(2026, 12, 19, 8, 0, 0, TimeSpan.Zero);
    private static readonly TimeZoneInfo _central = TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-6), "Test", "Test");

    [Fact]
    public async Task HeadsEachLevelWithItsDrillDownLink_TheSelectedOneBold_ThenTotalAndLastHarvested()
    {
        var query = new DashboardQuery(RepoFilter.All) { Family = Signal.Dependabot, Levels = ["High"] };

        var html = await RenderAsync(new DrillDown(Signal.Dependabot, ["High"], [], []), query);

        Assert.Contains("<th scope=\"col\" class=\"text-end\"><a href=\"alerts?family=dependabot&level=Critical\">Critical</a></th>", html, StringComparison.Ordinal);
        Assert.Contains("<a href=\"alerts?family=dependabot&level=High\" class=\"fw-bold\">High</a>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\" class=\"text-end\">Total</th>", html, StringComparison.Ordinal);
        Assert.Contains("<th scope=\"col\">Last harvested</th>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CurrentRow_ShowsEachCountWithADotForZero_ItsTotal_AndItsHarvestTimeInTheTimeZone()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.Current, _harvested, [1, 0, 1234, 2]);

        var html = await RenderAsync(new DrillDown(Signal.Dependabot, [], [row], []));

        Assert.Contains(
            "<th scope=\"row\" class=\"repo\">org/a</th><td class=\"text-end\">1</td><td class=\"text-end\">·</td><td class=\"text-end\">1,234</td><td class=\"text-end\">2</td><td class=\"text-end fw-semibold\">1,237</td>",
            Compact(html),
            StringComparison.Ordinal);
        Assert.Contains("<time datetime=\"2026-12-19T08:00:00.0000000+00:00\">2026-12-19 02:00</time>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("is-stale", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task StaleRow_IsMarkedStale_WithTheReasonAsTooltip()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.Stale, _harvested, [5]) { Failure = new RepoFailure(_harvested.AddHours(1), "timeout") };

        var html = await RenderAsync(new DrillDown(Signal.Secrets, [], [row], []));

        Assert.Contains("<tr class=\"is-stale\">", html, StringComparison.Ordinal);
        Assert.Contains("<span title=\"timeout\">stale</span>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoDataYetRow_SpansItsNoteOverTheCountsAndTotal_AndWasNeverHarvested()
    {
        var row = new DrillDownRow(new WatchedRepo("org/a"), RepoState.NoDataYet, null, []);

        var html = await RenderAsync(new DrillDown(Signal.Dependabot, [], [row], []));

        Assert.Contains("<td colspan=\"5\" class=\"na\">No data yet</td>", html, StringComparison.Ordinal);
        Assert.Contains("<span>never</span>", html, StringComparison.Ordinal);
    }

    private static Task<string> RenderAsync(DrillDown drillDown, DashboardQuery? query = null) =>
        Html.RenderAsync<CountTable>(new()
        {
            [nameof(CountTable.Model)] = CountTableModel.ForDrillDown(drillDown, query ?? new DashboardQuery(RepoFilter.All)),
            [nameof(CountTable.TimeZone)] = _central,
        });

    private static string Compact(string html) => System.Text.RegularExpressions.Regex.Replace(html, @">\s+<", "><");
}
