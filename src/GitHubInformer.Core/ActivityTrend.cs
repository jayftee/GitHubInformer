namespace GitHubInformer.Core;

/// <summary>
/// Which way the Net change tile says the open alerts moved in a period, which picks its colour.
/// </summary>
public enum ActivityTrend
{
    /// <summary>Not a trend tile, or a Net change of 0.</summary>
    Neutral,

    /// <summary>More alerts closed than opened: a negative Net change, shown green.</summary>
    Shrinking,

    /// <summary>More alerts opened than closed: a positive Net change, shown red.</summary>
    Growing,
}
