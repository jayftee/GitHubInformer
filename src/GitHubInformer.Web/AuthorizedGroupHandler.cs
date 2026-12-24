using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web;

/// <summary>
/// Grants <see cref="AuthorizedGroupRequirement"/> to members of the configured Windows group. The group is read
/// on every request, so changing it in settings needs no code change or rebuild.
/// </summary>
public sealed class AuthorizedGroupHandler : AuthorizationHandler<AuthorizedGroupRequirement>
{
    private readonly IOptionsMonitor<DashboardSettings> _settings;

    /// <summary>Initializes a new instance of the <see cref="AuthorizedGroupHandler"/> class.</summary>
    /// <param name="settings">The dashboard settings naming the group.</param>
    public AuthorizedGroupHandler(IOptionsMonitor<DashboardSettings> settings)
    {
        _settings = settings;
    }

    /// <inheritdoc />
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, AuthorizedGroupRequirement requirement)
    {
        ArgumentNullException.ThrowIfNull(context);
        if (context.User.IsInRole(_settings.CurrentValue.AuthorizedGroup))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}
