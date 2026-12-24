using System.Text.Json;
using GitHubInformer.Core;
using GitHubInformer.Core.Tests;
using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// The whole Cli process as Task Scheduler runs it: settings files in the content root, a real SQLite store, and the
/// development pickup folder instead of the relay (nothing is ever sent).
/// </summary>
public sealed class CliApplicationTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();
    private readonly string _contentRoot;

    public CliApplicationTests()
    {
        _contentRoot = Path.GetDirectoryName(_database.Path)!;
        WriteSettings(watchedRepos: ["repo13"]);
    }

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Snapshot_PrintsTheStoredSnapshot()
    {
        await HarvestAsync();

        var (exitCode, output, error) = await RunAsync("snapshot");

        Assert.True(exitCode == 0, error);
        Assert.Contains("repo13", output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NoCommand_ExitsWithUsageCode_AndListsEveryCommand()
    {
        var (exitCode, output, error) = await RunAsync();

        Assert.Equal(2, exitCode);
        Assert.Empty(output);
        Assert.Contains("Usage: ", error, StringComparison.Ordinal);
        Assert.Contains("  snapshot [--json]", error, StringComparison.Ordinal);
        Assert.Contains("  digest send", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("harvest")]
    [InlineData("digest")]
    [InlineData("send", "digest")]
    public async Task UnknownCommand_ExitsWithUsageCode(params string[] args)
    {
        var (exitCode, output, error) = await RunAsync(args);

        Assert.Equal(2, exitCode);
        Assert.Empty(output);
        Assert.Contains("Usage: ", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task InvalidSharedSettings_ExitWithCode1_NamingTheProblem_BeforeAnyCommandRuns()
    {
        WriteSettings(watchedRepos: []);

        var (exitCode, output, error) = await RunAsync("snapshot");

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        Assert.Contains("GitHub:WatchedRepos must list at least one Watched Repo.", error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_WithAPickupFolder_WritesTheDigestThereInsteadOfSending()
    {
        await HarvestAsync();

        var (exitCode, output, error) = await RunAsync("digest", "send", "--open");

        Assert.True(exitCode == 0, error);
        Assert.Equal($"Digest sent to 1 recipient(s).{Environment.NewLine}", output);
        var file = Assert.Single(Directory.GetFiles(Path.Combine(_contentRoot, "pickup"), "digest-*.eml"));
        using var message = await MimeMessage.LoadAsync(file, TestContext.Current.CancellationToken);
        Assert.Equal("team@example.com", Assert.Single(message.To.Mailboxes).Address);
        Assert.StartsWith("GitHub Informer: open items", message.Subject, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_WhenTheRelayIsUnreachable_ExitsWithCode1_OneLineOnStandardError_AndWritesTheErrorToTheLogFile()
    {
        await HarvestAsync();
        WriteSettings(watchedRepos: ["repo13"], smtpHost: "127.0.0.1", smtpPort: ClosedLocalPort(), pickupDirectory: string.Empty);

        var (exitCode, output, error) = await RunAsync("digest", "send", "--open");

        Assert.Equal(1, exitCode);
        Assert.Empty(output);
        var line = Assert.Single(error.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
        Assert.StartsWith("Digest not sent: ", line, StringComparison.Ordinal);
        Assert.EndsWith(" Details are in the Cli log.", line, StringComparison.Ordinal);
        var logText = string.Concat(Directory.GetFiles(Path.Combine(_contentRoot, "logs"), "*", SearchOption.AllDirectories).Select(File.ReadAllText));
        Assert.Contains("Digest not sent.", logText, StringComparison.Ordinal);
        Assert.Contains("Exception", logText, StringComparison.Ordinal);
    }

    private static int ClosedLocalPort()
    {
        // Bind to a free port, then release it: nothing listens there, so a connection is refused at once.
        using var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        listener.Start();
        var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        return port;
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string contentRoot, string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await CliApplication.RunAsync(args, contentRoot, output, error);
        return (exitCode, output.ToString(), error.ToString());
    }

    private Task<(int ExitCode, string Output, string Error)> RunAsync(params string[] args) => RunAsync(_contentRoot, args);

    private async Task HarvestAsync()
    {
        var shared = new SharedSettings { DatabasePath = _database.Path };
        shared.GitHub.WatchedRepos.Add("repo13");
        var gitHub = new FakeGitHubDataSource();
        gitHub.SetOpenPrs("repo13", 41);
        var harvester = new Harvester(gitHub, new SqliteSnapshotStore(_database.Path), Options.Create(shared), TimeProvider.System);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
    }

    private void WriteSettings(string[] watchedRepos, string smtpHost = "relay.example.invalid", int smtpPort = 25, string pickupDirectory = "pickup")
    {
        var appSettings = new
        {
            SharedSettingsPath = "shared.json",
            Smtp = new { Host = smtpHost, Port = smtpPort, PickupDirectory = pickupDirectory },
            Digest = new { Recipients = new[] { "team@example.com" } },
            Logs = new { Folder = "logs" },
            Logging = new { LogLevel = new { Default = "Warning" } },
        };
        var sharedSettings = new
        {
            GitHub = new { OrganizationUrl = "https://github.com/OrgRootName", WatchedRepos = watchedRepos },
            DatabasePath = Path.GetFileName(_database.Path),
            DashboardBaseUrl = "https://informer.example.com/dashboard/",
            Email = new { Sender = "github-informer@example.com" },
        };
        File.WriteAllText(Path.Combine(_contentRoot, "appsettings.json"), JsonSerializer.Serialize(appSettings));
        File.WriteAllText(Path.Combine(_contentRoot, "shared.json"), JsonSerializer.Serialize(sharedSettings));
    }
}
