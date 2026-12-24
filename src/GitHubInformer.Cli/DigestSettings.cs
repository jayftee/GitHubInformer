namespace GitHubInformer.Cli;

/// <summary>
/// The Cli's <c>Digest</c> settings.
/// </summary>
public sealed class DigestSettings
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Digest";

    /// <summary>Gets the addresses the Digest goes to; a distribution list is fine.</summary>
    public IList<string> Recipients { get; } = new List<string>();
}
