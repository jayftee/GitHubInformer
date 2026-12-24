namespace GitHubInformer.Core;

/// <summary>
/// The Period Selector's choices, in display order. Weeks run Sunday to Saturday.
/// </summary>
public enum PeriodKind
{
    /// <summary>Today so far.</summary>
    Today,

    /// <summary>The whole of yesterday.</summary>
    Yesterday,

    /// <summary>Since the most recent Sunday (today, on a Sunday).</summary>
    ThisWeek,

    /// <summary>The full Sunday-to-Saturday week before this one.</summary>
    LastWeek,

    /// <summary>Since the 1st of this month.</summary>
    ThisMonth,

    /// <summary>Today plus the 29 days before.</summary>
    Last30Days,
}
