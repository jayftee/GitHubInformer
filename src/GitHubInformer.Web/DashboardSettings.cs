namespace GitHubInformer.Web;

/// <summary>
/// The dashboard's own settings, in its <c>appsettings.json</c>.
/// </summary>
public sealed class DashboardSettings
{
    /// <summary>The configuration section holding these settings.</summary>
    public const string SectionName = "Dashboard";

    /// <summary>
    /// Gets or sets the Windows group whose members are Authorized Users, used exactly as written (e.g. <c>SOME_AD_GROUP</c>).
    /// Empty or absent leaves the dashboard open to anyone, with no Windows sign-in (see <see cref="DashboardAccess"/>).
    /// </summary>
    public string AuthorizedGroup { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets how often, in minutes, every dashboard page reloads itself so a wall TV stays current
    /// (0 to 1440; 0 or absent turns auto-reload off).
    /// </summary>
    public int AutoReloadIntervalMinutes { get; set; }
}
