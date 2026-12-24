using GitHubInformer.Core;
using GitHubInformer.Data;
using GitHubInformer.Exports;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web.Tests;

public sealed class OpenItemsExportEndpointTests : IDisposable
{
    private static readonly DateTimeOffset _now = new(2026, 12, 23, 16, 35, 0, TimeSpan.Zero);

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "GitHubInformer.Tests", Guid.NewGuid().ToString("N"));
    private readonly SqliteSnapshotStore _store;

    public OpenItemsExportEndpointTests()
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
    public async Task OpenItems_DownloadsTheWorkbook_ForTheRepoFilterInTheQueryString()
    {
        var at = _now.AddMinutes(-5);
        await _store.SaveHarvestAsync(
            new HarvestResult(at, DateOnly.FromDateTime(at.UtcDateTime), [new RepoHarvest(new WatchedRepo("alpha"), new RepoSignals([])), new RepoHarvest(new WatchedRepo("beta"), new RepoSignals([]))]),
            TestContext.Current.CancellationToken);
        var settings = new SharedSettings();
        settings.GitHub.WatchedRepos.Add("alpha");
        settings.GitHub.WatchedRepos.Add("beta");
        var context = new DefaultHttpContext();
        context.Request.QueryString = new QueryString("?repos=beta");

        var result = await ExportEndpoints.DownloadOpenItemsAsync(context, _store, Options.Create(settings), new FixedClock(_now));

        Assert.Equal(ExportFile.ContentType, result.ContentType);
        Assert.StartsWith("GitHubInformer-open-", result.FileDownloadName, StringComparison.Ordinal);
        using var workbook = new ClosedXML.Excel.XLWorkbook(new MemoryStream(result.FileContents.ToArray()));
        var repos = workbook.Worksheet(OpenItemsExport.SummarySheetName).Column(1).CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("beta", repos);
        Assert.DoesNotContain("alpha", repos);
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
