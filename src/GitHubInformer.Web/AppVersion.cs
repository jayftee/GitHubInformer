using System.Reflection;

namespace GitHubInformer.Web;

/// <summary>
/// The version of the dashboard, as the footer shows it.
/// </summary>
internal static class AppVersion
{
    /// <summary>
    /// Gets the version without the source-control suffix the SDK appends (<c>1.2.3+commit</c>).
    /// </summary>
    public static string Current { get; } =
        (typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0")
        .Split('+')[0];
}
