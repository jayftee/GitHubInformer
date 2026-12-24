using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class DependabotAlertsTests : IDisposable
{
    private const string FirstPage = "https://api.github.com/repos/OrgRootName/repo35/dependabot/alerts?state=open&classification=general,malware&per_page=100";
    private const string SecondPage = "https://api.github.com/repositories/123/dependabot/alerts?per_page=100&state=open&classification=general%2Cmalware&after=Y3Vyc29y";
    private const string Pulls = "https://api.github.com/repos/OrgRootName/repo35/pulls?state=open&per_page=100";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public DependabotAlertsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(FirstPage, "dependabot-alerts.page1.json", $"<{SecondPage}>; rel=\"next\", <{SecondPage}>; rel=\"last\"");
        _handler.Serve(SecondPage, "dependabot-alerts.page2.json", $"<{FirstPage}>; rel=\"first\"");
        _handler.Serve(Pulls, "pulls.page2.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo35/code-scanning/alerts?state=open&per_page=100", "code-scanning-alerts.none.json");
        _handler.ServeNoSecretScanningAlerts("repo35");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_RequestsOpenDependabotAndMalwareAlerts_FollowingLinkNext()
    {
        await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        var dependabotRequests = _handler.Requests.Select(r => r.RequestUri!).Where(u => u.AbsolutePath.EndsWith("/dependabot/alerts", StringComparison.Ordinal));
        Assert.Equal([new Uri(FirstPage), new Uri(SecondPage)], dependabotRequests);
    }

    [Fact]
    public async Task FetchSignals_MalwareClassifiedAdvisory_IsAMalwareAlertNotADependabotAlert()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        var malware = Assert.Single(signals.MalwareAlerts);
        Assert.Equal(8, malware.Number);
        Assert.Equal("Malware in evil-pkg", malware.Title);
        Assert.Equal(new Uri("https://github.com/OrgRootName/repo35/security/dependabot/8"), malware.HtmlUrl);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero), malware.OpenedAt);
        Assert.DoesNotContain(signals.DependabotAlerts, a => a.Number == 8);
    }

    [Fact]
    public async Task FetchSignals_GeneralOrUnclassifiedAdvisories_AreDependabotAlertsRatedByAdvisorySeverity()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo35"), TestContext.Current.CancellationToken);

        Assert.Equal(
            [(7, Severity.High), (9, Severity.Critical), (3, Severity.Medium), (2, Severity.Low)],
            signals.DependabotAlerts.Select(a => (a.Number, a.Severity)));
        var alert7 = signals.DependabotAlerts[0];
        Assert.Equal("Prototype pollution in lodash", alert7.Title);
        Assert.Equal(new Uri("https://github.com/OrgRootName/repo35/security/dependabot/7"), alert7.HtmlUrl);
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 15, 4, 5, TimeSpan.Zero), alert7.OpenedAt);
    }
}
