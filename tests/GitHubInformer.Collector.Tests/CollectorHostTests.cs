using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Collector.Tests;

/// <summary>
/// The Collector host as started from its command line, in a temporary install folder (settings, database and logs).
/// GitHub and the clock are always replaced, so no test reaches GitHub; no Event Log source is set, so nothing is written there.
/// </summary>
public sealed class CollectorHostTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "GitHubInformer.Tests", Guid.NewGuid().ToString("N"));
    private readonly ScriptedGitHub _gitHub = new();
    private readonly LogCapture _log = new();

    public CollectorHostTests()
    {
        Directory.CreateDirectory(_root);
        WriteSharedSettings(harvestIntervalMinutes: 15);
    }

    public void Dispose()
    {
        _log.Dispose();
        SqliteConnection.ClearAllPools();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public async Task MissingPat_FailsFast_AndIsLoggedAsFatal()
    {
        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => RunAsync(CancellationToken.None, withToken: false));

        Assert.Contains("GitHub:Token (the PAT) is missing", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, _gitHub.Calls);
        Assert.Contains("GitHub Informer Collector stopped on a fatal error.", ReadLogFile(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidSharedSettings_FailFast_AndAreLoggedAsFatal()
    {
        WriteSharedSettings(harvestIntervalMinutes: 1);

        var error = await Assert.ThrowsAsync<OptionsValidationException>(() => RunAsync(CancellationToken.None));

        Assert.Contains("HarvestIntervalMinutes must be at least 5; it is 1.", error.Message, StringComparison.Ordinal);
        Assert.Equal(0, _gitHub.Calls);
        Assert.Contains("GitHub Informer Collector stopped on a fatal error.", ReadLogFile(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ValidSettings_HarvestIntoTheDatabaseAtStart_AndTheCollectorStopsCleanlyOnShutdown()
    {
        _gitHub.SetOpenPrs("repo13", 2);
        using var shutdown = new CancellationTokenSource();

        var run = RunAsync(shutdown.Token);
        await _log.WaitForAsync(e => e.Message.StartsWith("Harvest of 1 Watched Repos stored", StringComparison.Ordinal));
        await shutdown.CancelAsync();
        await run;

        var store = new SqliteSnapshotStore(Path.Combine(_root, "githubinformer.db"));
        var snapshot = await store.GetLatestSnapshotAsync(TestContext.Current.CancellationToken);
        Assert.Equal(2, Assert.Single(snapshot.Repos).OpenPrCount);
        var logFile = ReadLogFile();
        Assert.Contains("GitHub Informer Collector started.", logFile, StringComparison.Ordinal);
        Assert.Contains("GitHub Informer Collector stopped.", logFile, StringComparison.Ordinal);
        Assert.DoesNotContain("fatal", logFile, StringComparison.OrdinalIgnoreCase);
    }

    private Task RunAsync(CancellationToken shutdown, bool withToken = true)
    {
        string[] args =
        [
            $"--contentRoot={_root}",
            "--environment=Test",
            "--SharedSettingsPath=githubinformer.shared.json",
            "--Logs:Folder=logs",
            .. withToken ? ["--GitHub:Token=github_pat_test"] : Array.Empty<string>(),
        ];
        return CollectorHost.RunAsync(
            args,
            services => services
                .AddSingleton<IGitHubDataSource>(_gitHub)
                .AddSingleton<TimeProvider>(new FakeTimeProvider(new DateTimeOffset(2026, 12, 19, 8, 0, 0, TimeSpan.Zero)))
                .AddSingleton<ILoggerProvider>(_log),
            shutdown);
    }

    private void WriteSharedSettings(int harvestIntervalMinutes)
    {
        var json = $$"""
            {
              "GitHub": { "OrganizationUrl": "https://github.com/OrgRootName", "WatchedRepos": [ "repo13" ] },
              "HarvestIntervalMinutes": {{harvestIntervalMinutes}},
              "DatabasePath": "githubinformer.db"
            }
            """;
        File.WriteAllText(Path.Combine(_root, "githubinformer.shared.json"), json);
    }

    private string ReadLogFile() => File.ReadAllText(Assert.Single(Directory.GetFiles(Path.Combine(_root, "logs"))));
}
