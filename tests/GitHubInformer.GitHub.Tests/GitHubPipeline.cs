using GitHubInformer.Core;
using Microsoft.Extensions.Logging.Abstractions;

namespace GitHubInformer.GitHub.Tests;

/// <summary>
/// Builds the GitHub adapter's request pipeline as the Collector does: conditional requests outside, rate-limit back-off inside.
/// </summary>
internal static class GitHubPipeline
{
    /// <summary>Creates the handler chain over the fake GitHub.</summary>
    /// <param name="gitHub">The fake GitHub.</param>
    /// <param name="etags">The ETag store.</param>
    /// <param name="clock">The clock the back-off waits on.</param>
    /// <returns>The outermost handler; disposing it disposes the chain.</returns>
    public static HttpMessageHandler CreateHandler(RecordedGitHubHandler gitHub, IETagStore etags, TimeProvider clock)
    {
        var rateLimit = new RateLimitHandler(clock, NullLogger<RateLimitHandler>.Instance);
        rateLimit.InnerHandler = gitHub;
        var conditional = new ConditionalRequestHandler(etags);
        conditional.InnerHandler = rateLimit;
        return conditional;
    }
}
