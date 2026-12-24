using GitHubInformer.Core;
using GitHubInformer.Data;
using GitHubInformer.Exports;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web.Tests;

public sealed class ActivityExportEndpointTests : IDisposable
{
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 16, 35, 0, TimeSpan.Zero);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GitHubInformer.Tests", Guid.NewGuid().ToString("N"));
    private readonly SqliteSnapshotStore _store;

    public ActivityExportEndpointTests()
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
    public async Task Activity_DownloadsTheWorkbook_ForThePeriodAndRepoFilterInTheQueryString()
    {
        await SeedAsync();
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?repos=beta&period=yesterday");

        var result = await ExportEndpoints.DownloadActivityAsync(context, _store, Options.Create(Settings()), new FixedClock(_now));

        Assert.Equal(ExportFile.ContentType, result.ContentType);
        Assert.Equal($"GitHubInformer-activity-yesterday-{Yesterday():yyyy-MM-dd}.xlsx", result.FileDownloadName);
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(result.FileContents.ToArray()));
        Assert.Equal(["2"], workbook.Worksheet(ActivityExport.ActivitySheetName).RowsUsed().Skip(1).Select(r => r.Cell(4).GetString()));
    }

    [Fact]
    public async Task Activity_UnknownOrMissingPeriod_FallsBackToToday()
    {
        await SeedAsync();
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?period=fortnight");

        var result = await ExportEndpoints.DownloadActivityAsync(context, _store, Options.Create(Settings()), new FixedClock(_now));

        Assert.StartsWith("GitHubInformer-activity-today-", result.FileDownloadName, StringComparison.Ordinal);
    }

    private static DateOnly Yesterday() => DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(_now, TimeZoneInfo.Local).DateTime).AddDays(-1);

    private static SharedSettings Settings()
    {
        var settings = new SharedSettings();
        settings.GitHub.WatchedRepos.Add("alpha");
        settings.GitHub.WatchedRepos.Add("beta");
        return settings;
    }

    // One merged PR per repo, both at noon yesterday in the server's time zone.
    private async Task SeedAsync()
    {
        var at = _now.AddMinutes(-5);
        var noon = Period.StartOfDay(Yesterday(), TimeZoneInfo.Local).AddHours(12);
        RepoHarvest Repo(string name, int number) => new(
            new WatchedRepo(name),
            new RepoSignals([])
            {
                Activity = [new Activity(new WatchedRepo(name), Signal.OpenPrs, number, ActivityOutcome.Merged, noon, "Bump", new Uri($"https://github.com/org/{name}/pull/{number}"), noon.AddDays(-3)) { Level = PrGroup.Human.ToString() }],
            });
        await _store.SaveHarvestAsync(
            new HarvestResult(at, DateOnly.FromDateTime(at.UtcDateTime), [Repo("alpha", 1), Repo("beta", 2)]),
            TestContext.Current.CancellationToken);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
