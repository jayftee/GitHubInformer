namespace GitHubInformer.Core;

/// <summary>
/// The rating of a Code Quality Alert: a Severity for security findings, otherwise Error, Warning or Note.
/// </summary>
public enum CodeQualityLevel
{
    /// <summary>Critical security finding.</summary>
    Critical,

    /// <summary>High security finding.</summary>
    High,

    /// <summary>Medium security finding.</summary>
    Medium,

    /// <summary>Low security finding.</summary>
    Low,

    /// <summary>Quality-only finding rated Error.</summary>
    Error,

    /// <summary>Quality-only finding rated Warning.</summary>
    Warning,

    /// <summary>Quality-only finding rated Note, or not rated at all.</summary>
    Note,
}
