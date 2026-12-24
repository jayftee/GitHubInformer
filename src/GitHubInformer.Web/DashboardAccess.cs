namespace GitHubInformer.Web;

/// <summary>
/// Whether the dashboard is restricted to Authorized Users. It is open to anyone when <see cref="DashboardSettings.AuthorizedGroup"/>
/// is empty, which eases development; decided once at startup, so clearing the group on a running host keeps it locked until a restart.
/// </summary>
public static partial class DashboardAccess
{
    /// <summary>Tells whether the dashboard is open to anyone, with no Windows sign-in or group check.</summary>
    /// <param name="authorizedGroup">The configured <see cref="DashboardSettings.AuthorizedGroup"/>, or <see langword="null"/> when absent.</param>
    /// <returns><see langword="true"/> when no group is configured.</returns>
    public static bool IsOpen(string? authorizedGroup) => string.IsNullOrWhiteSpace(authorizedGroup);

    /// <summary>Warns that the dashboard is open to anyone.</summary>
    /// <param name="logger">The logger.</param>
    [LoggerMessage(Level = LogLevel.Warning, Message = "Dashboard:AuthorizedGroup is empty: the dashboard is open to anyone, with no Windows sign-in. Set it on every deployed server.")]
    public static partial void LogOpen(ILogger logger);
}
