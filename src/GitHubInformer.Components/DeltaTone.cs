namespace GitHubInformer.Components;

/// <summary>
/// How a <see cref="DeltaBadge"/> colours a change since yesterday.
/// </summary>
public enum DeltaTone
{
    /// <summary>An alert figure: a rise is worse (red ▲), a fall is better (green ▼).</summary>
    Alert,

    /// <summary>A neutral figure, such as Open PRs: either direction is grey.</summary>
    Neutral,
}
