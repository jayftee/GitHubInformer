using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class CodeQualityAlertsTests : IDisposable
{
    private const string FirstPage = "https://api.github.com/repos/OrgRootName/repo35/code-scanning/alerts?state=open&per_page=100";
    private const string SecondPage = "https://api.github.com/repositories/123/code-scanning/alerts?state=open&per_page=100&page=2";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public CodeQualityAlertsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(FirstPage, "code-scanning-alerts.page1.json", $"<{SecondPage}>; rel=\"next\", <{SecondPage}>; rel=\"last\"");
        _handler.Serve(SecondPage, "code-scanning-alerts.page2.json", $"<{FirstPage}>; rel=\"prev\", <{FirstPage}>; rel=\"first\"");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo35/pulls?state=open&per_page=100", "pulls.page2.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo35/dependabot/alerts?state=open&classification=general,malware&per_page=100", "dependabot-alerts.none.json");
        _handler.ServeNoSecretScanningAlerts("repo35");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_RequestsOpenCodeScanningAlerts_FollowingLinkNext()
    {
        await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        var codeScanningRequests = _handler.Requests.Select(r => r.RequestUri!).Where(u => u.AbsolutePath.EndsWith("/code-scanning/alerts", StringComparison.Ordinal));
        Assert.Equal([new Uri(FirstPage), new Uri(SecondPage)], codeScanningRequests);
    }

    [Fact]
    public async Task FetchSignals_SecuritySeverityLevelPresent_WinsOverRuleSeverity()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        var alert21 = signals.CodeQualityAlerts.Single(a => a.Number == 21);
        Assert.Equal(CodeQualityLevel.High, alert21.Level);
        Assert.Equal("Database query built from user-controlled sources", alert21.Title);
        Assert.Equal(new Uri("https://github.com/OrgRootName/repo35/security/code-scanning/21"), alert21.HtmlUrl);
        Assert.Equal(new DateTimeOffset(2026, 11, 20, 8, 15, 0, TimeSpan.Zero), alert21.OpenedAt);
        Assert.Equal(CodeQualityLevel.Critical, signals.CodeQualityAlerts.Single(a => a.Number == 24).Level);
    }

    [Fact]
    public async Task FetchSignals_NoSecuritySeverityLevel_RatedByRuleSeverityWithUnratedAsNote()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        Assert.Equal(
            [(22, CodeQualityLevel.Error), (23, CodeQualityLevel.Note), (25, CodeQualityLevel.Warning), (26, CodeQualityLevel.Note)],
            signals.CodeQualityAlerts.Where(a => a.Number is not 21 and not 24).Select(a => (a.Number, a.Level)));
    }
}
