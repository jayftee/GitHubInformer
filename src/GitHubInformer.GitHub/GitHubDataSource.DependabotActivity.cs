using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>
/// The closed Dependabot and Malware alerts of a Watched Repo, as Activity.
/// </summary>
public sealed partial class GitHubDataSource
{
    // Fixed: Remediated. Dismissed by a person: Dismissed, with who, reason and comment. Dismissed by a rule: Auto-dismissed.
    // Malware-classified advisories are Malware Activity; the rest are Dependabot Activity, at the advisory's Severity.
    private static Activity ToDependabotActivity(WatchedRepo repo, DependabotAlertItem alert)
    {
        var (outcome, closedAt) = alert.State switch
        {
            "fixed" => (ActivityOutcome.Remediated, alert.FixedAt),
            "dismissed" => (ActivityOutcome.Dismissed, alert.DismissedAt),
            "auto_dismissed" => (ActivityOutcome.AutoDismissed, alert.AutoDismissedAt),
            var state => throw new InvalidDataException($"Unexpected closed Dependabot alert state '{state}'."),
        };
        var malware = IsMalware(alert);
        return new Activity(
            repo,
            malware ? Signal.Malware : Signal.Dependabot,
            alert.Number,
            outcome,
            closedAt ?? alert.UpdatedAt,
            alert.SecurityAdvisory.Summary,
            alert.HtmlUrl,
            alert.CreatedAt)
        {
            Level = malware ? CountLevel.All : ToSeverity(alert.SecurityAdvisory.Severity).ToString(),
            Actor = outcome == ActivityOutcome.Dismissed ? alert.DismissedBy?.Login : null,
            Reason = outcome == ActivityOutcome.Dismissed ? alert.DismissedReason : null,
            Comment = outcome == ActivityOutcome.Dismissed ? alert.DismissedComment : null,
        };
    }

    private async Task<IEnumerable<Activity>> FetchClosedDependabotAlertsAsync(WatchedRepo repo, ActivityFetch fetch, CancellationToken cancellationToken)
    {
        if (!fetch.Current.IsEnabled(CountFamily.Dependabot))
        {
            return [];
        }

        var alerts = await GetAllPagesAsync<DependabotAlertItem>(
            RepoUrl(repo, "dependabot/alerts?state=fixed,dismissed,auto_dismissed&classification=general,malware&sort=updated&direction=desc&per_page=100"),
            cancellationToken,
            isTooOld: a => a.UpdatedAt < fetch.Since).ConfigureAwait(false) ?? [];
        return alerts.Select(a => ToDependabotActivity(repo, a)).ToList();
    }
}
