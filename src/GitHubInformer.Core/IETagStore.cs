namespace GitHubInformer.Core;

/// <summary>
/// Stores, per GitHub request URL, the last successful response and its ETag, so the next Harvest can send a conditional request and reuse the response on <c>304 Not Modified</c>.
/// </summary>
public interface IETagStore
{
    /// <summary>Reads the stored response for one request URL.</summary>
    /// <param name="url">The absolute request URL (one page of one request for one Watched Repo).</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The stored response, or <see langword="null"/> if none.</returns>
    Task<ETaggedResponse?> GetETaggedResponseAsync(Uri url, CancellationToken cancellationToken);

    /// <summary>Stores, or replaces, the response for one request URL.</summary>
    /// <param name="url">The absolute request URL.</param>
    /// <param name="response">The response and its ETag.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>A task that completes when the response is stored.</returns>
    Task SaveETaggedResponseAsync(Uri url, ETaggedResponse response, CancellationToken cancellationToken);
}
