using Microsoft.AspNetCore.Authorization;

namespace GitHubInformer.Web;

/// <summary>
/// Requires membership of the configured Windows group (<see cref="DashboardSettings.AuthorizedGroup"/>).
/// </summary>
public sealed class AuthorizedGroupRequirement : IAuthorizationRequirement
{
}
