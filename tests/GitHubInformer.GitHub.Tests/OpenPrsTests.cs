using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class OpenPrsTests : IDisposable
{
    private const string Token = "github_pat_TEST_ONLY_not_a_real_token";
    private const string FirstPage = "https://api.github.com/repos/OrgRootName/repo13/pulls?state=open&per_page=100";
    private const string SecondPage = "https://api.github.com/repositories/123456/pulls?state=open&per_page=100&page=2";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public OpenPrsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), Token));
        _handler.Serve(FirstPage, "pulls.page1.json", $"<{SecondPage}>; rel=\"next\", <{SecondPage}>; rel=\"last\"");
        _handler.Serve(SecondPage, "pulls.page2.json", $"<{FirstPage}>; rel=\"prev\", <{FirstPage}>; rel=\"first\"");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=open&classification=general,malware&per_page=100", "dependabot-alerts.none.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/code-scanning/alerts?state=open&per_page=100", "code-scanning-alerts.none.json");
        _handler.ServeNoSecretScanningAlerts("repo13");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_PullsSpanTwoPages_FollowsLinkNextAndReturnsEveryOpenPr()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo13"), TestContext.Current.CancellationToken);

        Assert.Equal([new Uri(FirstPage), new Uri(SecondPage)], _handler.Requests.Select(r => r.RequestUri).Where(u => u!.AbsolutePath.EndsWith("/pulls", StringComparison.Ordinal)));
        Assert.Equal([41, 40, 12], signals.OpenPrs.Select(pr => pr.Number));
        var pr41 = signals.OpenPrs[0];
        Assert.Equal("Bump lodash from 4.17.20 to 4.17.21", pr41.Title);
        Assert.Equal(new Uri("https://github.com/OrgRootName/repo13/pull/41"), pr41.HtmlUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 18, 10, 0, 0, TimeSpan.Zero), pr41.OpenedAt);
        Assert.Equal(("dependabot[bot]", true), (pr41.Author, pr41.AuthorIsBot));
        Assert.Equal(("jdoe_org", false), (signals.OpenPrs[1].Author, signals.OpenPrs[1].AuthorIsBot));
    }

    [Fact]
    public async Task FetchSignals_EveryRequest_SendsThePatAndGitHubHeaders()
    {
        await _gitHub.FetchSignalsAsync(new WatchedRepo("repo13"), TestContext.Current.CancellationToken);

        Assert.NotEmpty(_handler.Requests);
        Assert.All(_handler.Requests, request =>
        {
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal(Token, request.Headers.Authorization?.Parameter);
            Assert.Equal("application/vnd.github+json", request.Headers.Accept.Single().MediaType);
            Assert.Equal("2022-11-28", request.Headers.GetValues("X-GitHub-Api-Version").Single());
            Assert.NotEmpty(request.Headers.UserAgent);
        });
    }
}
