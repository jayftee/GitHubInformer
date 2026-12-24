namespace GitHubInformer.GitHub;

/// <summary>
/// Reads GitHub's pagination <c>Link</c> header.
/// </summary>
internal static class LinkHeader
{
    /// <summary>Gets the <c>rel="next"</c> URL, or <see langword="null"/> on the last (or only) page.</summary>
    /// <param name="response">A GitHub list response.</param>
    /// <returns>The next page's absolute URL, used verbatim.</returns>
    public static Uri? NextPage(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out var values))
        {
            return null;
        }

        foreach (var link in values.SelectMany(v => v.Split(',')))
        {
            var parts = link.Split(';', StringSplitOptions.TrimEntries);
            if (parts.Length > 1
                && parts.Skip(1).Any(p => string.Equals(p, "rel=\"next\"", StringComparison.Ordinal))
                && parts[0].StartsWith('<') && parts[0].EndsWith('>'))
            {
                return new Uri(parts[0][1..^1]);
            }
        }

        return null;
    }
}
