using System.Net;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

public sealed class FailureResponsesTests : IDisposable
{
    private const string Repo = "https://api.github.com/repos/OrgRootName/repo13/";
    private const string Pulls = Repo + "pulls?state=open&per_page=100";
    private const string Dependabot = Repo + "dependabot/alerts?state=open&classification=general,malware&per_page=100";
    private const string CodeScanning = Repo + "code-scanning/alerts?state=open&per_page=100";
    private const string SecretScanning = Repo + "secret-scanning/alerts?state=open&hide_secret=true&per_page=100";

    private readonly RecordedGitHubHandler _handler = new();
    private readonly HttpClient _httpClient;
    private readonly GitHubDataSource _gitHub;

    public FailureResponsesTests()
    {
        _httpClient = new HttpClient(_handler);
        _gitHub = new GitHubDataSource(_httpClient, GitHubConnection.ForOrganization(new Uri("https://github.com/OrgRootName"), "github_pat_TEST_ONLY_not_a_real_token"));
        _handler.Serve(Pulls, "pulls.page2.json");
        _handler.Serve(Dependabot, "dependabot-alerts.page2.json");
        _handler.Serve(CodeScanning, "code-scanning-alerts.page2.json");
        _handler.ServeNoSecretScanningAlerts("repo13");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
        _handler.Dispose();
    }

    [Fact]
    public async Task FetchSignals_AllFamiliesAnswer_NothingIsNotEnabled()
    {
        var signals = await FetchAsync();

        Assert.Empty(signals.NotEnabledFamilies);
    }

    [Fact]
    public async Task FetchSignals_DependabotAlertsDisabled_DependabotAndMalwareAreNotEnabledOthersStillHarvested()
    {
        _handler.ServeError(Dependabot, HttpStatusCode.Forbidden, "dependabot-disabled.403.json");

        var signals = await FetchAsync();

        Assert.Equal([CountFamily.Dependabot, CountFamily.Malware], signals.NotEnabledFamilies);
        Assert.DoesNotContain(signals.Counts, c => c.Family is CountFamily.Dependabot or CountFamily.Malware);
        Assert.NotEmpty(signals.OpenPrs);
        Assert.NotEmpty(signals.CodeQualityAlerts);
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "code-scanning-advanced-security-not-enabled.403.json")]
    [InlineData(HttpStatusCode.Forbidden, "code-scanning-code-security-not-enabled.403.json")]
    [InlineData(HttpStatusCode.NotFound, "code-scanning-no-analysis.404.json")]
    [InlineData(HttpStatusCode.NotFound, "code-scanning-no-default-branch.404.json")]
    public async Task FetchSignals_CodeScanningNotEnabledOrNotSetUp_CodeQualityIsNotEnabled(HttpStatusCode status, string fixture)
    {
        _handler.ServeError(CodeScanning, status, fixture);

        var signals = await FetchAsync();

        Assert.Equal([CountFamily.CodeQuality], signals.NotEnabledFamilies);
        Assert.Empty(signals.CodeQualityAlerts);
        Assert.NotEmpty(signals.DependabotAlerts);
    }

    // Observed on Watched Repos without secret scanning: a 404 whose message is exactly "Not Found".
    [Theory]
    [InlineData("secret-scanning-not-found.404.json")]
    [InlineData("secret-scanning-disabled.404.json")]
    public async Task FetchSignals_SecretScanningAnswers404_SecretScanningIsNotEnabledAndGenericCallSkipped(string fixture)
    {
        _handler.ServeError(SecretScanning, HttpStatusCode.NotFound, fixture);

        var signals = await FetchAsync();

        Assert.Equal([CountFamily.SecretScanning], signals.NotEnabledFamilies);
        Assert.Single(_handler.Requests, r => r.RequestUri!.AbsolutePath.EndsWith("/secret-scanning/alerts", StringComparison.Ordinal));
    }

    [Fact]
    public async Task FetchSignals_MissingPermission_FailsTheRepoNamingThePermission()
    {
        _handler.ServeError(CodeScanning, HttpStatusCode.Forbidden, "missing-permission.403.json", ("X-Accepted-GitHub-Permissions", "security_events=read"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(FetchAsync);

        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
        Assert.Contains("Resource not accessible by personal access token", error.Message, StringComparison.Ordinal);
        Assert.Contains("security_events=read", error.Message, StringComparison.Ordinal);
        Assert.Contains("code-scanning/alerts", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FetchSignals_RepoNotFound_FailsTheRepo()
    {
        _handler.ServeError(Pulls, HttpStatusCode.NotFound, "not-found.404.json");

        var error = await Assert.ThrowsAsync<HttpRequestException>(FetchAsync);

        Assert.Equal(HttpStatusCode.NotFound, error.StatusCode);
        Assert.Contains("Not Found", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FetchSignals_PrimaryRateLimitExhausted_FailsTheRepoWithResetTime()
    {
        _handler.ServeError(
            Dependabot,
            HttpStatusCode.Forbidden,
            "rate-limit-exceeded.403.json",
            ("x-ratelimit-limit", "5000"),
            ("x-ratelimit-remaining", "0"),
            ("x-ratelimit-reset", "1798000000"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(FetchAsync);

        Assert.Contains("rate limit", error.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("2026-12-23 04:26:40Z", error.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task FetchSignals_SecondaryRateLimitOnADisabledLookingEndpoint_FailsRatherThanNotEnabled()
    {
        _handler.ServeError(SecretScanning, HttpStatusCode.TooManyRequests, "secondary-rate-limit.429.json", ("retry-after", "60"));

        var error = await Assert.ThrowsAsync<HttpRequestException>(FetchAsync);

        Assert.Equal(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.Contains("secondary rate limit", error.Message, StringComparison.Ordinal);
    }

    private Task<RepoSignals> FetchAsync() => _gitHub.FetchSignalsAsync(new WatchedRepo("repo13"), TestContext.Current.CancellationToken);
}
