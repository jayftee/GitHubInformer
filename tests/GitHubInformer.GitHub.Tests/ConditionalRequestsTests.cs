using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class ConditionalRequestsTests : IDisposable
{
    private const string Repo = "repo13";
    private const string PullsPage1 = "https://api.github.com/repos/OrgRootName/repo13/pulls?state=open&per_page=100";
    private const string PullsPage2 = "https://api.github.com/repositories/123456/pulls?state=open&per_page=100&page=2";
    private const string Dependabot = "https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=open&classification=general,malware&per_page=100";

    private const string CodeScanning = "https://api.github.com/repos/OrgRootName/repo13/code-scanning/alerts?state=open&per_page=100";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly InMemoryETagStore _etags = new();
    private readonly InstantWaitClock _clock = new(new DateTimeOffset(2026, 12, 19, 12, 0, 0, TimeSpan.Zero));
    private readonly HttpMessageHandler _pipeline;
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public ConditionalRequestsTests()
    {
        _pipeline = GitHubPipeline.CreateHandler(_handler, _etags, _clock);
        _httpClient = new HttpClient(_pipeline, disposeHandler: false);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(PullsPage1, "pulls.page1.json", $"<{PullsPage2}>; rel=\"next\"", etag: "\"pulls-1\"");
        _handler.Serve(PullsPage2, "pulls.page2.json", etag: "W/\"pulls-2\"");
        _handler.Serve(Dependabot, "dependabot-alerts.none.json", etag: "\"dependabot\"");
        _handler.Serve(CodeScanning, "code-scanning-alerts.none.json", etag: "\"code-scanning\"");
        _handler.ServeNoSecretScanningAlerts(Repo);
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _pipeline.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_SecondHarvestUnchanged_SendsStoredETagsAndReusesThePreviousResultFrom304s()
    {
        var first = await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);
        _handler.Requests.Clear();

        var second = await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal(["\"pulls-1\"", "W/\"pulls-2\"", "\"dependabot\"", "\"code-scanning\""], _handler.Requests.Select(r => r.Headers.IfNoneMatch.SingleOrDefault()?.ToString()).OfType<string>());
        Assert.Equal([41, 40, 12], first.OpenPrs.Select(pr => pr.Number));
        Assert.Equal(first.OpenPrs, second.OpenPrs);
    }

    [Fact]
    public async Task FetchSignals_FirstPageUnchangedButSecondPageChanged_FollowsTheStoredLinkAndTakesTheNewSecondPage()
    {
        await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);
        _handler.Serve(PullsPage2, "pulls.page2.changed.json", etag: "W/\"pulls-2-changed\"");
        _handler.Requests.Clear();

        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo(Repo), TestContext.Current.CancellationToken);

        Assert.Equal([new Uri(PullsPage1), new Uri(PullsPage2)], _handler.Requests.Select(r => r.RequestUri).Where(u => u!.AbsolutePath.EndsWith("/pulls", StringComparison.Ordinal)));
        Assert.Equal([41, 40, 13], signals.OpenPrs.Select(pr => pr.Number));
    }
}
