using GitHubInformer.Data;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

namespace GitHubInformer.Core.Tests;

public sealed class ActivityHarvestTests : IDisposable
{
    private const string Exb = "repo13";
    private const string Skills = "repo35";
    private static readonly DateTimeOffset _harvestTime = new(2026, 12, 19, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset _longAgo = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly FakeGitHubDataSource _gitHub = new();
    private readonly FakeTimeProvider _clock = new(_harvestTime);

    public void Dispose() => _database.Dispose();

    [Fact]
    public async Task Harvest_ClosedPrs_StoredAsActivityWithTheirPrGroupFromTheAuthor()
    {
        var mergedAt = _harvestTime.AddHours(-2);
        var closedAt = _harvestTime.AddDays(-3);
        _gitHub.SetActivity(
            Exb,
            Pr(Exb, 41, ActivityOutcome.Merged, mergedAt) with { Author = "dependabot[bot]", AuthorIsBot = true, Actor = "jdoe_org" },
            Pr(Exb, 40, ActivityOutcome.ClosedNotMerged, closedAt) with { Author = "a-person" });
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, Exb).HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal(
            [
                new Activity(new WatchedRepo(Exb), Signal.OpenPrs, 41, ActivityOutcome.Merged, mergedAt, "PR 41", PrUrl(Exb, 41), _longAgo) { Level = "Dependabot", Actor = "jdoe_org" },
                new Activity(new WatchedRepo(Exb), Signal.OpenPrs, 40, ActivityOutcome.ClosedNotMerged, closedAt, "PR 40", PrUrl(Exb, 40), _longAgo) { Level = "Human" },
            ],
            log.Items);
    }

    [Fact]
    public async Task Harvest_AsksForActivitySinceMidnightOfTheFirstKeptDay()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.FindSystemTimeZoneById("America/Edmonton"));
        var store = new SqliteSnapshotStore(_database.Path);

        await CreateHarvester(store, Exb).HarvestAsync(TestContext.Current.CancellationToken);

        // 2026-12-19 07:30 in Edmonton; 31 days of retention before it.
        Assert.Equal(new DateTimeOffset(2026, 11, 18, 0, 0, 0, TimeSpan.FromHours(-7)), _gitHub.LastActivitySince);
    }

    [Fact]
    public async Task Harvest_GivesTheActivityFetchTheRepoActivityAlreadyStored()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb, Skills);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime) with { Actor = "jdoe_org" });
        _gitHub.SetActivity(Skills, Pr(Skills, 7, ActivityOutcome.Merged, _harvestTime));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        // The last fetch is the second repo's: it gets its own Activity only.
        Assert.Equal([(Skills, 7)], _gitHub.LastActivityKnown.Select(a => (a.Repo.Name, a.Number)));
    }

    [Fact]
    public async Task Harvest_RunTwice_ActivityUpsertedFromGitHubsCurrentState()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime.AddHours(-1)));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetActivity(
            Exb,
            Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime.AddHours(-1)) with { Title = "Renamed", Actor = "jdoe_org" },
            Pr(Exb, 42, ActivityOutcome.ClosedNotMerged, _harvestTime));

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([42, 41], log.Items.Select(a => a.Number));
        Assert.Equal(("Renamed", "jdoe_org"), (log.Items[1].Title, log.Items[1].Actor));
    }

    [Fact]
    public async Task Harvest_PrOpenAgain_ItsActivityRemoved()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.ClosedNotMerged, _harvestTime.AddHours(-1)), Pr(Exb, 42, ActivityOutcome.Merged, _harvestTime));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetActivity(Exb, Pr(Exb, 42, ActivityOutcome.Merged, _harvestTime));
        _gitHub.SetOpenPrs(Exb, 41);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([42], log.Items.Select(a => a.Number));
    }

    [Fact]
    public async Task Harvest_DependabotAndMalwareAlertsOpenAgain_TheirActivityRemoved()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        _gitHub.SetActivity(
            Exb,
            Alert(Exb, Signal.Dependabot, 7, ActivityOutcome.Remediated) with { Level = "High" },
            Alert(Exb, Signal.Malware, 8, ActivityOutcome.Dismissed) with { Actor = "jdoe_org", Reason = "inaccurate" },
            Alert(Exb, Signal.Dependabot, 9, ActivityOutcome.AutoDismissed) with { Level = "Low" });
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetActivity(Exb, Alert(Exb, Signal.Dependabot, 9, ActivityOutcome.AutoDismissed) with { Level = "Low" });
        _gitHub.SetDependabotAlerts(Exb, (7, Severity.High));
        _gitHub.SetMalwareAlerts(Exb, 8);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([(Signal.Dependabot, 9)], log.Items.Select(a => (a.Signal, a.Number)));
    }

    [Fact]
    public async Task Harvest_SecretOpenAgain_ItsActivityRemoved()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        _gitHub.SetActivity(Exb, Secret(Exb, 7, ActivityOutcome.Dismissed, _harvestTime.AddHours(-1)), Secret(Exb, 8, ActivityOutcome.Remediated, _harvestTime));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetActivity(Exb, Secret(Exb, 8, ActivityOutcome.Remediated, _harvestTime));
        _gitHub.SetSecretScanningAlerts(Exb, 7);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([(Signal.Secrets, 8)], log.Items.Select(a => (a.Signal, a.Number)));
    }

    [Fact]
    public async Task Harvest_CodeQualityAlertOpenAgain_ItsActivityRemoved()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        var dismissed = Alert(Exb, 7, ActivityOutcome.Dismissed, _harvestTime.AddHours(-1)) with { Level = "High", Actor = "jdoe_org", Reason = "won't fix", Comment = "Legacy." };
        var fixedAlert = Alert(Exb, 8, ActivityOutcome.Remediated, _harvestTime) with { Level = "Note" };
        _gitHub.SetActivity(Exb, dismissed, fixedAlert);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        var afterClosing = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        _gitHub.SetActivity(Exb, fixedAlert);
        _gitHub.SetCodeQualityAlerts(Exb, (7, CodeQualityLevel.High));

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var afterReopening = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([fixedAlert, dismissed], afterClosing.Items);
        Assert.Equal([fixedAlert], afterReopening.Items);
    }

    [Fact]
    public async Task Harvest_RepoFails_KeepsItsActivity()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb, Skills);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime.AddHours(-1)));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetFailure(Exb);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([41], log.Items.Select(a => a.Number));
    }

    [Fact]
    public async Task Activity_OlderThanRetention_PurgedOnlyAfterASuccessfulHarvest()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        var harvester = CreateHarvester(store, Exb);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime), Pr(Exb, 42, ActivityOutcome.Merged, _harvestTime.AddDays(2)));
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        _gitHub.SetActivity(Exb);
        _clock.Advance(TimeSpan.FromDays(32));
        _gitHub.SetFailure(Exb);
        await harvester.HarvestAsync(TestContext.Current.CancellationToken);
        var afterFailedHarvest = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        _gitHub.SetOpenPrs(Exb);

        await harvester.HarvestAsync(TestContext.Current.CancellationToken);

        var afterSuccessfulHarvest = await store.GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);
        Assert.Equal([42, 41], afterFailedHarvest.Items.Select(a => a.Number));
        Assert.Equal([42], afterSuccessfulHarvest.Items.Select(a => a.Number));
    }

    [Fact]
    public async Task GetActivity_ReadsOnlyActivityClosedSinceTheGivenTime()
    {
        var store = new SqliteSnapshotStore(_database.Path);
        _gitHub.SetActivity(Exb, Pr(Exb, 41, ActivityOutcome.Merged, _harvestTime.AddDays(-5)), Pr(Exb, 42, ActivityOutcome.Merged, _harvestTime.AddHours(-1)));
        await CreateHarvester(store, Exb).HarvestAsync(TestContext.Current.CancellationToken);

        var log = await store.GetActivityAsync(_harvestTime.AddDays(-1), TestContext.Current.CancellationToken);

        Assert.Equal([42], log.Items.Select(a => a.Number));
    }

    [Fact]
    public async Task GetActivity_BeforeTheFirstHarvest_Empty()
    {
        var log = await new SqliteSnapshotStore(_database.Path).GetActivityAsync(_longAgo, TestContext.Current.CancellationToken);

        Assert.Empty(log.Items);
    }

    private static Activity Pr(string repo, int number, ActivityOutcome outcome, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), Signal.OpenPrs, number, outcome, closedAt, $"PR {number}", PrUrl(repo, number), _longAgo);

    private static Activity Alert(string repo, Signal signal, int number, ActivityOutcome outcome) =>
        new(new WatchedRepo(repo), signal, number, outcome, _harvestTime.AddHours(-number), $"Alert {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/dependabot/{number}"), _longAgo);

    private static Activity Secret(string repo, int number, ActivityOutcome outcome, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), Signal.Secrets, number, outcome, closedAt, $"Secret {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/secret-scanning/{number}"), _longAgo);

    private static Uri PrUrl(string repo, int number) => new($"https://github.com/OrgRootName/{repo}/pull/{number}");

    private static Activity Alert(string repo, int number, ActivityOutcome outcome, DateTimeOffset closedAt) =>
        new(new WatchedRepo(repo), Signal.CodeQuality, number, outcome, closedAt, $"Rule {number}", new Uri($"https://github.com/OrgRootName/{repo}/security/code-scanning/{number}"), _longAgo);

    private Harvester CreateHarvester(ISnapshotStore store, params string[] watchedRepos)
    {
        var settings = new SharedSettings();
        foreach (var repo in watchedRepos)
        {
            settings.GitHub.WatchedRepos.Add(repo);
        }

        return new Harvester(_gitHub, store, Options.Create(settings), _clock);
    }
}
