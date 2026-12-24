namespace GitHubInformer.Core;

/// <summary>
/// How an Activity closed. Alerts are Remediated, Dismissed or Auto-dismissed; pull requests are Merged or Closed (not merged).
/// </summary>
public enum ActivityOutcome
{
    /// <summary>An alert GitHub reports as fixed, or a secret resolved as revoked.</summary>
    Remediated,

    /// <summary>An alert closed by a person without a fix, with a reason and optional comment.</summary>
    Dismissed,

    /// <summary>A Dependabot alert closed by a rule, not a person.</summary>
    AutoDismissed,

    /// <summary>A pull request merged.</summary>
    Merged,

    /// <summary>A pull request closed without merging.</summary>
    ClosedNotMerged,
}
