namespace GitHubInformer.GitHub;

/// <summary>
/// Where and as whom the GitHub adapter calls the REST API: the API base and organization derived from the organization URL, plus the PAT.
/// </summary>
/// <remarks>Deliberately not a record, so the token never appears in a generated <c>ToString</c>.</remarks>
public sealed class GitHubConnection
{
    private static readonly Uri _gitHubComApi = new("https://api.github.com/");

    private GitHubConnection(Uri apiBaseUrl, string organization, string token)
    {
        ApiBaseUrl = apiBaseUrl;
        Organization = organization;
        Token = token;
    }

    /// <summary>Gets the REST API base, with a trailing slash.</summary>
    public Uri ApiBaseUrl { get; }

    /// <summary>Gets the organization login that owns the Watched Repos.</summary>
    public string Organization { get; }

    /// <summary>Gets the personal access token sent as the bearer credential.</summary>
    public string Token { get; }

    /// <summary>Derives the connection from an organization URL such as <c>https://github.com/OrgRootName</c>.</summary>
    /// <param name="organizationUrl">The organization's page on github.com.</param>
    /// <param name="token">The personal access token.</param>
    /// <returns>The connection to <c>https://api.github.com</c> for that organization.</returns>
    public static GitHubConnection ForOrganization(Uri organizationUrl, string token)
    {
        ArgumentNullException.ThrowIfNull(organizationUrl);
        ArgumentException.ThrowIfNullOrWhiteSpace(token);
        if (!organizationUrl.IsAbsoluteUri || !string.Equals(organizationUrl.Host, "github.com", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("The organization URL must be on https://github.com.", nameof(organizationUrl));
        }

        var organization = organizationUrl.AbsolutePath.Trim('/');
        if (organization.Length == 0 || organization.Contains('/', StringComparison.Ordinal))
        {
            throw new ArgumentException("The organization URL must name exactly one organization.", nameof(organizationUrl));
        }

        return new GitHubConnection(_gitHubComApi, organization, token);
    }
}
