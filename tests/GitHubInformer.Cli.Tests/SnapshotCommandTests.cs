using System.Text.Json;
using GitHubInformer.Core;
using GitHubInformer.Core.Tests;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// <c>snapshot [--json]</c> end to end: real Harvests from a fake GitHub into a real SQLite store, then the command prints that store.
/// </summary>
public sealed class SnapshotCommandTests : IDisposable
{
    private static readonly DateTimeOffset _today = new(2026, 12, 19, 11, 50, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_today.AddDays(-1));
    private readonly SharedSettings _shared = new() { DatabasePath = "unused" };

    public SnapshotCommandTests()
    {
        _shared.GitHub.WatchedRepos.Add("repo13");
        _shared.GitHub.WatchedRepos.Add("repo35");
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Snapshot_PrintsATableWithTotalsThenOneRowPerWatchedRepo()
    {
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.High), (2, Severity.High));
        _gitHub.SetOpenPrs("repo35", 41);
        await HarvestAsync(_today);

        var (exitCode, output, error) = await RunAsync("snapshot");

        Assert.True(exitCode == 0, error);
        var lines = output.Split(Environment.NewLine);
        Assert.StartsWith("Last harvested: 2026-", lines[0], StringComparison.Ordinal);
        Assert.DoesNotContain("WARNING", output, StringComparison.Ordinal);
        var total = Assert.Single(lines, l => l.StartsWith("Total", StringComparison.Ordinal));
        Assert.Matches(@"\|\s+2(\s|$)", total);
        Assert.Matches(@"\|\s+1(\s|$)", total);
        Assert.Single(lines, l => l.StartsWith("repo13 ", StringComparison.Ordinal));
        Assert.Single(lines, l => l.StartsWith("repo35 ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_BeforeAnyHarvest_SaysNeverAndNoDataYetForEveryRepo()
    {
        var (exitCode, output, error) = await RunAsync("snapshot");

        Assert.True(exitCode == 0, error);
        Assert.Contains("Last harvested: never", output, StringComparison.Ordinal);
        Assert.Contains("WARNING: data may be out of date (no Harvest in the last 15 minutes).", output, StringComparison.Ordinal);
        Assert.Contains("No data yet: repo13, repo35", output, StringComparison.Ordinal);
        Assert.Matches(@"repo35\s+\|.*\|\s+No data yet", output);
    }

    [Fact]
    public async Task Snapshot_WhenTheLastHarvestIsOld_WarnsThatTheDataMayBeOutOfDate()
    {
        await HarvestAsync(_today);
        _clock.Advance(TimeSpan.FromMinutes(_shared.StaleWarningAfterMinutes + 1));

        var (exitCode, output, _) = await RunAsync("snapshot");

        Assert.Equal(0, exitCode);
        Assert.Contains("WARNING: data may be out of date (no Harvest in the last 15 minutes).", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Snapshot_RepoFailingAfterAGoodHarvest_IsShownStaleWithItsFailure()
    {
        _gitHub.SetOpenPrs("repo35", 41);
        await HarvestAsync(_today.AddMinutes(-5));
        _gitHub.SetFailure("repo35");
        await HarvestAsync(_today);

        var (exitCode, output, _) = await RunAsync("snapshot");

        Assert.Equal(0, exitCode);
        Assert.Matches(@"Failed repo35 at \d{4}-\d{2}-\d{2} \d{2}:\d{2}: .*repo35 is unreachable\.", output);
        Assert.Matches(@"repo35\s+\|.*\|\s+stale", output);
    }

    [Fact]
    public async Task Snapshot_NotEnabledFamily_IsNamedAndShownAsADash()
    {
        _gitHub.SetCodeQualityAlerts("repo13", (1, CodeQualityLevel.Error));
        _gitHub.SetNotEnabled("repo35", CountFamily.CodeQuality);
        await HarvestAsync(_today);

        var (exitCode, output, _) = await RunAsync("snapshot");

        Assert.Equal(0, exitCode);
        Assert.Contains($"Not enabled on repo35: {CountFamily.CodeQuality} (shown as —, excluded from totals)", output, StringComparison.Ordinal);
        Assert.Contains("Enabled in: Malware 2/2, Secrets 2/2, Vulnerability 2/2, Code Quality 1/2", output, StringComparison.Ordinal);
        Assert.Matches(@"repo35\s+\|.*—", output);
    }

    [Fact]
    public async Task SnapshotJson_PrintsTheCountsAsJson()
    {
        _gitHub.SetOpenPrs("repo13", 41, 42);
        _gitHub.SetFailure("repo35");
        await HarvestAsync(_today);

        var (exitCode, output, error) = await RunAsync("snapshot", "--json");

        Assert.True(exitCode == 0, error);
        using var json = JsonDocument.Parse(output);
        var root = json.RootElement;
        Assert.Equal(_today, root.GetProperty("lastHarvestedAt").GetDateTimeOffset());
        Assert.False(root.GetProperty("isStale").GetBoolean());
        Assert.Equal(15, root.GetProperty("staleWarningAfterMinutes").GetInt32());
        var openPrs = Assert.Single(root.GetProperty("totals").EnumerateArray(), c => c.GetProperty("family").GetString() == CountFamily.OpenPr && c.GetProperty("level").GetString() == nameof(PrGroup.Human));
        Assert.Equal(2, openPrs.GetProperty("count").GetInt32());
        var repos = root.GetProperty("repos").EnumerateArray().ToList();
        Assert.Equal(["repo13", "repo35"], repos.Select(r => r.GetProperty("repo").GetString()));
        Assert.Equal("NoDataYet", repos[1].GetProperty("state").GetString());
    }

    [Fact]
    public async Task SnapshotJson_WhenStale_SaysSo()
    {
        var (exitCode, output, _) = await RunAsync("snapshot", "--JSON");

        Assert.Equal(0, exitCode);
        using var json = JsonDocument.Parse(output);
        Assert.True(json.RootElement.GetProperty("isStale").GetBoolean());
        Assert.Equal(JsonValueKind.Null, json.RootElement.GetProperty("lastHarvestedAt").ValueKind);
    }

    [Fact]
    public async Task Snapshot_UnknownOption_ExitsWithUsageCodeAndPrintsNothing()
    {
        var (exitCode, output, error) = await RunAsync("snapshot", "--json", "--csv");

        Assert.Equal(2, exitCode);
        Assert.Empty(output);
        Assert.StartsWith("Unknown option(s): --csv. Usage: snapshot [--json]", error, StringComparison.Ordinal);
    }

    private async Task HarvestAsync(DateTimeOffset at)
    {
        _clock.SetUtcNow(at);
        var harvester = new Harvester(_gitHub, new SqliteSnapshotStore(_database.Path), Options.Create(_shared), _clock);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
    }

    private async Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args)
    {
        var runner = new CliCommandRunner([new SnapshotCommand(new SqliteSnapshotStore(_database.Path), Options.Create(_shared), _clock)]);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await runner.RunAsync(args, output, error, TestContext.Current.CancellationToken);
        return (exitCode, output.ToString(), error.ToString());
    }
}
