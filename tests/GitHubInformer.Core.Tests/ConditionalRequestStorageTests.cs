using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class ConditionalRequestStorageTests : IDisposable
{
    private static readonly Uri _pulls = new("https://api.github.com/repos/OrgRootName/repo13/pulls?state=open&per_page=100");

    private readonly TemporaryDatabase _database = new();

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task ETaggedResponse_BeforeAnythingIsStored_IsNull()
    {
        var store = new SqliteSnapshotStore(_database.Path);

        Assert.Null(await store.GetETaggedResponseAsync(_pulls, TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ETaggedResponse_SavedTwice_SurvivesARestartAsTheLatestOne()
    {
        var collector = new SqliteSnapshotStore(_database.Path);
        await collector.SaveETaggedResponseAsync(_pulls, new ETaggedResponse("\"v1\"", "[1]", "<https://api.github.com/repositories/1/pulls?page=2>; rel=\"next\""), TestContext.Current.CancellationToken);
        await collector.SaveETaggedResponseAsync(_pulls, new ETaggedResponse("W/\"v2\"", "[]", null), TestContext.Current.CancellationToken);

        var restarted = new SqliteSnapshotStore(_database.Path);

        Assert.Equal(new ETaggedResponse("W/\"v2\"", "[]", null), await restarted.GetETaggedResponseAsync(_pulls, TestContext.Current.CancellationToken));
        Assert.Null(await restarted.GetETaggedResponseAsync(new Uri("https://api.github.com/repos/OrgRootName/repo35/pulls?state=open&per_page=100"), TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Harvest_RecordsTheRateLimitRemainingGitHubReported()
    {
        var gitHub = new FakeGitHubDataSource { RateLimitRemaining = 4321 };
        gitHub.SetOpenPrs("repo13", 41);
        var store = new SqliteSnapshotStore(_database.Path);
        var settings = new SharedSettings();
        settings.GitHub.WatchedRepos.Add("repo13");
        var harvester = new Harvester(gitHub, store, Options.Create(settings), new FakeTimeProvider(new DateTimeOffset(2026, 12, 19, 14, 30, 0, TimeSpan.Zero)));

        var harvest = await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        Assert.Equal(4321, harvest.RateLimitRemaining);
        Assert.Equal(4321, (await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken)).RateLimitRemaining);
    }
}
