using System.Globalization;
using System.Text.Json;
using GitHubInformer.Core;
using Microsoft.Extensions.Configuration;

namespace GitHubInformer.Core.Tests;

public sealed class HostLoggingTests : IDisposable
{
    private readonly string _installRoot = Path.Combine(Path.GetTempPath(), "GitHubInformer.Tests", Guid.NewGuid().ToString("N"));

    public void Dispose() => Directory.Delete(_installRoot, recursive: true);

    [Fact]
    public void HostLog_IsWrittenAsDailyCompactJsonInTheLogsFolderResolvedAgainstTheContentRoot()
    {
        var contentRoot = Path.Combine(_installRoot, "app", "Collector");
        Directory.CreateDirectory(contentRoot);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Logs:Folder"] = @"..\..\logs\collector" })
            .Build();

        using (var logger = HostLogging.CreateLogger(configuration, contentRoot, "collector"))
        {
            logger.Information("Harvest of {RepoCount} Watched Repos stored.", 3);
        }

        var file = Assert.Single(Directory.GetFiles(Path.Combine(_installRoot, "logs", "collector")));
        Assert.Equal($"collector-{DateTime.Now.ToString("yyyyMMdd", CultureInfo.InvariantCulture)}.log", Path.GetFileName(file));
        using var line = JsonDocument.Parse(File.ReadLines(file).Single());
        Assert.Equal("Harvest of {RepoCount} Watched Repos stored.", line.RootElement.GetProperty("@mt").GetString());
        Assert.Equal(3, line.RootElement.GetProperty("RepoCount").GetInt32());
    }
}
