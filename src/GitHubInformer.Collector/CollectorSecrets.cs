namespace GitHubInformer.Collector;

/// <summary>
/// The Collector's secrets, read from <c>appsettings.Secrets.json</c> next to the Collector. Never committed.
/// </summary>
public sealed class CollectorSecrets
{
    /// <summary>The configuration section holding the secrets.</summary>
    public const string SectionName = "GitHub";

    /// <summary>Gets or sets the fine-grained personal access token used for every GitHub request.</summary>
    public string Token { get; set; } = string.Empty;
}
