using ClosedXML.Excel;
using GitHubInformer.Core;
using GitHubInformer.Core.Tests;
using GitHubInformer.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using MimeKit;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// <c>digest send</c> end to end: real Harvests from a fake GitHub into a real SQLite store, then the command composes
/// the Digest from that store alone and hands it to a capturing mailer (nothing is ever sent).
/// </summary>
public sealed class DigestSendTests : IDisposable
{
    // A Saturday: yesterday is 2026-12-18, this week started on Sunday 2026-12-13, last week on 2026-12-06.
    private static readonly DateTimeOffset _today = new(2026, 12, 19, 11, 50, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _yesterdayAfternoon = new(2026, 12, 18, 15, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_today.AddDays(-7));
    private readonly CapturingDigestMailer _mailer = new();
    private readonly SharedSettings _shared = new()
    {
        DatabasePath = "unused",
        DashboardBaseUrl = new Uri("https://informer.example.com/dashboard"),
        Email = { Sender = "github-informer@example.com", ReplyTo = "security-team@example.com" },
    };

    private readonly DigestSettings _digest = new() { Recipients = { "team@example.com", "lead@example.com" } };

    public DigestSendTests()
    {
        _shared.GitHub.WatchedRepos.Add("repo13");
        _shared.GitHub.WatchedRepos.Add("repo35");
    }

    public void Dispose()
    {
        _mailer.Dispose();
        _database.Dispose();
    }

    [Theory]
    [InlineData]
    [InlineData("--period")]
    [InlineData("--period", "tomorrow")]
    [InlineData("--period", "--open")]
    [InlineData("--open", "--now")]
    [InlineData("--period", "today", "--period", "yesterday")]
    [InlineData("--open", "--open")]
    public async Task DigestSend_WithoutAValidChoiceOfAttachments_ExitsWithUsageCodeAndSendsNothing(params string[] options)
    {
        await HarvestAsync(_today);
        await using var provider = DigestServices(_mailer);
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await runner.RunAsync(["digest", "send", .. options], output, error, TestContext.Current.CancellationToken);

        Assert.Equal(2, exitCode);
        Assert.Contains("Usage: digest send [--period today|yesterday|this-week|last-week|this-month|last-30-days] [--open]", error.ToString(), StringComparison.Ordinal);
        Assert.Empty(output.ToString());
        Assert.Empty(_mailer.Sent);
    }

    [Theory]
    [InlineData("today", "GitHubInformer-activity-today-2026-12-19.xlsx")]
    [InlineData("yesterday", "GitHubInformer-activity-yesterday-2026-12-18.xlsx")]
    [InlineData("this-week", "GitHubInformer-activity-this-week-2026-12-13.xlsx")]
    [InlineData("last-week", "GitHubInformer-activity-last-week-2026-12-06.xlsx")]
    [InlineData("this-month", "GitHubInformer-activity-this-month-2026-12-01.xlsx")]
    [InlineData("LAST-30-DAYS", "GitHubInformer-activity-last-30-days-2026-11-20.xlsx")]
    public async Task DigestSend_Period_AttachesOnlyTheActivityExportOfThatPeriod(string period, string fileName)
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--period", period);

        Assert.Equal([fileName], AttachmentNames());
    }

    [Fact]
    public async Task DigestSend_Open_AttachesOnlyTheOpenItemsExport()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--open");

        Assert.Equal(["GitHubInformer-open-2026-12-19-1150.xlsx"], AttachmentNames());
    }

    [Fact]
    public async Task DigestSend_PeriodAndOpen_AttachesTheActivityExportThenTheOpenItemsExport()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--open", "--period", "yesterday");

        Assert.Equal(["GitHubInformer-activity-yesterday-2026-12-18.xlsx", "GitHubInformer-open-2026-12-19-1150.xlsx"], AttachmentNames());
    }

    [Fact]
    public async Task DigestSend_AttachesTheDashboardsWorkbooks_WithTheirItems()
    {
        _gitHub.SetDependabotAlerts("repo13", (3, Severity.High));
        SeedYesterdaysActivity();
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "yesterday", "--open");

        var attachments = SentDigest().Attachments.OfType<MimePart>().ToList();
        Assert.All(attachments, a => Assert.Equal("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", a.ContentType.MimeType));
        using var activity = OpenWorkbook(attachments[0]);
        Assert.Equal(["Summary", "Activity"], activity.Worksheets.Select(w => w.Name));
        var titles = activity.Worksheet("Activity").CellsUsed().Select(c => c.GetString()).ToList();
        Assert.Contains("Advisory 1", titles);
        Assert.Contains("Bump", titles);
        using var open = OpenWorkbook(attachments[1]);
        Assert.Equal(["Summary", "Items"], open.Worksheets.Select(w => w.Name));
        Assert.Contains(open.Worksheet("Items").CellsUsed(), c => c.GetString() == "Advisory 3");
    }

    [Fact]
    public async Task DigestSend_SendsOneDigestFromTheSenderToTheRecipients()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--open");

        var message = SentDigest();
        Assert.Equal(["team@example.com", "lead@example.com"], message.To.Mailboxes.Select(m => m.Address));
        Assert.Equal("github-informer@example.com", Assert.Single(message.From.Mailboxes).Address);
        Assert.Equal("security-team@example.com", Assert.Single(message.ReplyTo.Mailboxes).Address);
    }

    [Theory]
    [InlineData("GitHub Informer: activity yesterday (2026-12-18) + open items", "--period", "yesterday", "--open")]
    [InlineData("GitHub Informer: activity last week (2026-12-06 to 2026-12-12)", "--period", "last-week")]
    [InlineData("GitHub Informer: activity last 30 days (2026-11-20 to 2026-12-19)", "--period", "last-30-days")]
    [InlineData("GitHub Informer: open items", "--open")]
    public async Task DigestSend_Subject_NamesWhatIsAttached(string subject, params string[] options)
    {
        await HarvestAsync(_today);

        await SendDigestAsync(options);

        Assert.Equal(subject, SentDigest().Subject);
    }

    [Fact]
    public async Task DigestSend_Body_IsPlainTextOnly_WithNoHtmlOrInlineImage()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "yesterday", "--open");

        var message = SentDigest();
        Assert.Null(message.HtmlBody);
        Assert.DoesNotContain(message.BodyParts.OfType<MimePart>(), p => p.ContentType.MediaType == "image");
        Assert.StartsWith("GitHub Informer Digest", message.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_Body_GivesThePeriodsHeadlineNumbers_AndNamesTheAttachment()
    {
        SeedYesterdaysActivity();
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "yesterday");

        var text = SentDigest().TextBody;
        Assert.Contains("Activity, Yesterday: 2026-12-18", text, StringComparison.Ordinal);
        Assert.Contains("  Remediated: 1 (Vulnerability 1 · Code Quality 0 · Malware 0 · Secrets 0)", text, StringComparison.Ordinal);
        Assert.Contains("  Dismissed: 1 (Without comment 1)", text, StringComparison.Ordinal);
        Assert.Contains("  PRs merged: 1 (Dependabot 0 · AI Garage 0 · Other automation 0 · Human 1)", text, StringComparison.Ordinal);
        Assert.Contains("  New alerts: 1 (", text, StringComparison.Ordinal);
        Assert.Contains("  Net change: -1 (New 1 − closed 2)", text, StringComparison.Ordinal);
        Assert.Contains("  Attached: GitHubInformer-activity-yesterday-2026-12-18.xlsx", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Open items", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_Body_PeriodWithinTheRetention_NoKeptSinceNoteEvenWhenNothingClosedEarlyInIt()
    {
        SeedYesterdaysActivity();
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "last-30-days");

        Assert.DoesNotContain("partly covered", SentDigest().TextBody, StringComparison.Ordinal);
        Assert.DoesNotContain("starts on", SentDigest().TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_Body_PeriodStartingBeforeTheRetentionStart_SaysItIsOnlyPartlyCovered()
    {
        _shared.HistoryRetentionDays = 5;
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "last-30-days");

        Assert.Contains("  Activity kept since 2026-12-14: earlier Activity isn't kept, so this period is only partly covered.", SentDigest().TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_Body_GivesTheOpenTotalsPerSignal_AndNamesTheAttachment()
    {
        _gitHub.SetDependabotAlerts("repo13", (1, Severity.Critical), (2, Severity.High));
        _gitHub.SetSecretScanningAlerts("repo35", 3);
        _gitHub.SetOpenPrs("repo13", 41);
        _gitHub.SetOpenPrs("repo35", 42, 43);
        _gitHub.SetNotEnabled("repo13", CountFamily.CodeQuality);
        _gitHub.SetNotEnabled("repo35", CountFamily.CodeQuality);
        await HarvestAsync(_today);

        await SendDigestAsync("--open");

        var text = SentDigest().TextBody;
        Assert.Contains(
            string.Join(
                Environment.NewLine,
                "Open items now:",
                "  Malware: 0",
                "  Secrets: 1",
                "  Vulnerability: 2",
                "  Code Quality: Not enabled",
                "  Open PRs: 3",
                "  Attached: GitHubInformer-open-2026-12-19-1150.xlsx"),
            text,
            StringComparison.Ordinal);
        Assert.DoesNotContain("Remediated", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_Body_GivesTheHarvestTimeWithItsTimeZone_AndLinksToTheOverviewAndTheActivityPageForThePeriod()
    {
        await HarvestAsync(_today);
        _clock.SetLocalTimeZone(TimeZoneInfo.CreateCustomTimeZone("Test", TimeSpan.FromHours(-6), "Test", "Canada Central Standard Time"));

        await SendDigestAsync("--period", "last-week", "--open");

        var text = SentDigest().TextBody;
        Assert.Contains("Last harvested: 2026-12-19 05:50 Canada Central Standard Time", text, StringComparison.Ordinal);
        Assert.Contains("Overview: https://informer.example.com/dashboard/", text, StringComparison.Ordinal);
        Assert.Contains("Activity page: https://informer.example.com/dashboard/activity?period=last-week", text, StringComparison.Ordinal);
        Assert.DoesNotContain("WARNING", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_OpenOnly_LinksToTheActivityPageWithoutAPeriod()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--open");

        Assert.Contains($"Activity page: https://informer.example.com/dashboard/activity{Environment.NewLine}", SentDigest().TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_WhenStale_WarnsInTheBodyAndSubject_ButIsStillSent()
    {
        await HarvestAsync(_today);
        _clock.Advance(TimeSpan.FromMinutes(_shared.StaleWarningAfterMinutes + 1));

        await SendDigestAsync("--open");

        var message = SentDigest();
        Assert.Equal("GitHub Informer: open items · data may be out of date", message.Subject);
        Assert.Contains("WARNING: Data may be out of date: no Harvest in the last 15 minutes.", message.TextBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task DigestSend_BeforeAnyHarvest_IsStillSent_WarningThatNoHarvestHasSucceeded()
    {
        await SendDigestAsync("--period", "yesterday", "--open");

        var text = SentDigest().TextBody;
        Assert.Contains("Last harvested: never", text, StringComparison.Ordinal);
        Assert.Contains("WARNING: Data may be out of date: no Harvest has succeeded yet.", text, StringComparison.Ordinal);
        Assert.Contains("No data yet: repo13, repo35", text, StringComparison.Ordinal);
        Assert.Equal(2, SentDigest().Attachments.Count());
    }

    [Fact]
    public async Task DigestSend_WhenEverythingIsZero_IsStillSent()
    {
        await HarvestAsync(_today);

        await SendDigestAsync("--period", "yesterday", "--open");

        var text = SentDigest().TextBody;
        Assert.Contains("  Remediated: 0", text, StringComparison.Ordinal);
        Assert.Contains("  Net change: 0", text, StringComparison.Ordinal);
        Assert.Contains("  Vulnerability: 0", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Snapshot_RunsWithoutDigestSettings_WhileDigestSendFailsNamingEachMissingSetting()
    {
        _gitHub.SetOpenPrs("repo13", 41);
        await HarvestAsync(_today);
        _shared.Email.Sender = string.Empty;
        _shared.DashboardBaseUrl = null;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["Smtp:Host"] = string.Empty })
            .Build();
        var services = new ServiceCollection()
            .AddLogging()
            .AddSingleton<TimeProvider>(_clock)
            .AddSingleton<ISnapshotStore>(new SqliteSnapshotStore(_database.Path))
            .AddSingleton(Options.Create(_shared))
            .AddSingleton<ICliCommand, SnapshotCommand>()
            .AddDigest()
            .AddDigestSettings(configuration, AppContext.BaseDirectory);
        await using var provider = services.BuildServiceProvider();
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());

        using var snapshotOutput = new StringWriter();
        using var snapshotError = new StringWriter();
        var snapshotExitCode = await runner.RunAsync(["snapshot"], snapshotOutput, snapshotError, TestContext.Current.CancellationToken);

        using var digestOutput = new StringWriter();
        using var digestError = new StringWriter();
        var digestExitCode = await runner.RunAsync(["digest", "send", "--open"], digestOutput, digestError, TestContext.Current.CancellationToken);

        Assert.True(snapshotExitCode == 0, snapshotError.ToString());
        Assert.Contains("repo13", snapshotOutput.ToString(), StringComparison.Ordinal);
        Assert.Equal(1, digestExitCode);
        foreach (var setting in new[] { "Digest:Recipients", "Email:Sender", "DashboardBaseUrl", "Smtp:Host" })
        {
            Assert.Contains(setting, digestError.ToString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task DigestSend_WhenTheMailerFails_ExitsWithCode1_OneLineOnStandardError_AndLogsTheFullError()
    {
        await HarvestAsync(_today);
        using var log = new CapturingLoggerProvider();
        await using var provider = DigestServices(new FailingDigestMailer(), log);
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await runner.RunAsync(["digest", "send", "--open"], output, error, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Empty(output.ToString());
        Assert.Equal(
            $"Digest not sent: The relay is down. Details are in the Cli log.{Environment.NewLine}",
            error.ToString());
        var entry = Assert.Single(log.Entries, e => e.Level == LogLevel.Error);
        Assert.Contains("Digest not sent", entry.Message, StringComparison.Ordinal);
        Assert.IsType<IOException>(entry.Exception);
    }

    [Fact]
    public async Task DigestSend_WhenTheErrorMessageSpansSeveralLines_ShowsOnlyTheFirstLineOnStandardError()
    {
        await HarvestAsync(_today);
        await using var provider = DigestServices(new FailingDigestMailer("Handshake failed.\n\nThe certificate could not be validated."));
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());
        using var output = new StringWriter();
        using var error = new StringWriter();

        var exitCode = await runner.RunAsync(["digest", "send", "--open"], output, error, TestContext.Current.CancellationToken);

        Assert.Equal(1, exitCode);
        Assert.Equal(
            $"Digest not sent: Handshake failed. Details are in the Cli log.{Environment.NewLine}",
            error.ToString());
    }

    [Fact]
    public async Task DigestSend_WhenCancelled_PropagatesTheCancellation()
    {
        await HarvestAsync(_today);
        await using var provider = DigestServices(new FailingDigestMailer(cancel: true));
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());
        using var output = new StringWriter();
        using var error = new StringWriter();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => runner.RunAsync(["digest", "send", "--open"], output, error, TestContext.Current.CancellationToken));
    }

    private static XLWorkbook OpenWorkbook(MimePart attachment)
    {
        Assert.NotNull(attachment.Content);
        var content = new MemoryStream();
        attachment.Content.DecodeTo(content);
        content.Position = 0;
        return new XLWorkbook(content);
    }

    // On repo13 yesterday: a Vulnerability remediated, one dismissed without comment (opened yesterday, so also a
    // New alert), and a human PR merged.
    private void SeedYesterdaysActivity()
    {
        var repo = new WatchedRepo("repo13");
        var longAgo = new DateTimeOffset(2026, 11, 1, 0, 0, 0, TimeSpan.Zero);
        _gitHub.SetActivity(
            "repo13",
            new Activity(repo, Signal.Dependabot, 1, ActivityOutcome.Remediated, _yesterdayAfternoon, "Advisory 1", new Uri("https://github.com/OrgRootName/repo13/security/dependabot/1"), longAgo) { Level = "High" },
            new Activity(repo, Signal.Dependabot, 2, ActivityOutcome.Dismissed, _yesterdayAfternoon, "Advisory 2", new Uri("https://github.com/OrgRootName/repo13/security/dependabot/2"), _yesterdayAfternoon.AddHours(-6)) { Level = "Low", Reason = "tolerable_risk" },
            new Activity(repo, Signal.OpenPrs, 41, ActivityOutcome.Merged, _yesterdayAfternoon, "Bump", new Uri("https://github.com/OrgRootName/repo13/pull/41"), longAgo) { Level = PrGroup.Human.ToString() });
    }

    private async Task HarvestAsync(DateTimeOffset at)
    {
        _clock.SetUtcNow(at);
        var harvester = new Harvester(_gitHub, new SqliteSnapshotStore(_database.Path), Options.Create(_shared), _clock);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
    }

    private ServiceProvider DigestServices(IDigestMailer mailer, ILoggerProvider? log = null) => new ServiceCollection()
        .AddLogging(b =>
        {
            if (log is not null)
            {
                b.AddProvider(log);
            }
        })
        .AddSingleton<TimeProvider>(_clock)
        .AddSingleton<ISnapshotStore>(new SqliteSnapshotStore(_database.Path))
        .AddSingleton(Options.Create(_shared))
        .AddSingleton(Options.Create(_digest))
        .AddDigest()
        .AddSingleton(mailer)
        .BuildServiceProvider();

    private async Task SendDigestAsync(params string[] options)
    {
        await using var provider = DigestServices(_mailer);
        using var output = new StringWriter();
        using var error = new StringWriter();
        var runner = new CliCommandRunner(provider.GetServices<ICliCommand>());

        var exitCode = await runner.RunAsync(["digest", "send", .. options], output, error, TestContext.Current.CancellationToken);

        Assert.True(exitCode == 0, error.ToString());
    }

    private MimeMessage SentDigest() => Assert.Single(_mailer.Sent);

    private List<string?> AttachmentNames() => [.. SentDigest().Attachments.OfType<MimePart>().Select(a => a.FileName)];
}
