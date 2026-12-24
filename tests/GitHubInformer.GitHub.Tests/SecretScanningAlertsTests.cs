using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class SecretScanningAlertsTests : IDisposable
{
    private const string GenericSecretTypes =
        "ec_private_key,generic_private_key,http_basic_authentication_header,http_bearer_authentication_header,"
        + "mongodb_connection_string,mysql_connection_url,openssh_private_key,pgp_private_key,"
        + "postgres_connection_string,rsa_private_key,password";

    private const string DefaultFirstPage = "https://api.github.com/repos/OrgRootName/repo13/secret-scanning/alerts?state=open&hide_secret=true&per_page=100";
    private const string DefaultSecondPage = "https://api.github.com/repositories/123456/secret-scanning/alerts?state=open&hide_secret=true&per_page=100&page=2";
    private const string Generic = "https://api.github.com/repos/OrgRootName/repo13/secret-scanning/alerts?state=open&hide_secret=true&secret_type=" + GenericSecretTypes + "&per_page=100";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public SecretScanningAlertsTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(DefaultFirstPage, "secret-scanning-alerts.default.page1.json", $"<{DefaultSecondPage}>; rel=\"next\", <{DefaultSecondPage}>; rel=\"last\"");
        _handler.Serve(DefaultSecondPage, "secret-scanning-alerts.default.page2.json", $"<{DefaultFirstPage}>; rel=\"first\"");
        _handler.Serve(Generic, "secret-scanning-alerts.generic.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/pulls?state=open&per_page=100", "pulls.page2.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/dependabot/alerts?state=open&classification=general,malware&per_page=100", "dependabot-alerts.none.json");
        _handler.Serve("https://api.github.com/repos/OrgRootName/repo13/code-scanning/alerts?state=open&per_page=100", "code-scanning-alerts.none.json");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_RequestsDefaultTypesPagedThenGenericTypes_BothWithHideSecret()
    {
        await _gitHub.FetchSignalsAsync(new WatchedRepo("repo13"), TestContext.Current.CancellationToken);

        var secretRequests = _handler.Requests.Select(r => r.RequestUri!).Where(u => u.AbsolutePath.EndsWith("/secret-scanning/alerts", StringComparison.Ordinal)).ToList();
        Assert.Equal([new Uri(DefaultFirstPage), new Uri(DefaultSecondPage), new Uri(Generic)], secretRequests);
        Assert.All(secretRequests, u => Assert.Contains("hide_secret=true", u.Query, StringComparison.Ordinal));
        Assert.Contains("secret_type=" + GenericSecretTypes + "&", secretRequests[2].Query, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FetchSignals_DefaultAndGenericResults_MergeIntoOneListWithoutDuplicates()
    {
        var signals = await _gitHub.FetchSignalsAsync(new WatchedRepo("repo13"), TestContext.Current.CancellationToken);

        Assert.Equal([5, 4, 1, 2], signals.SecretScanningAlerts.Select(a => a.Number));
        Assert.Equal(
            new SecretScanningAlert(2, "RSA Private Key", new Uri("https://github.com/OrgRootName/repo13/security/secret-scanning/2"), new DateTimeOffset(2026, 9, 1, 8, 0, 0, TimeSpan.Zero)),
            signals.SecretScanningAlerts[3]);
    }
}
