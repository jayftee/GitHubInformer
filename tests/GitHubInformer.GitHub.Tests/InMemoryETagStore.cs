using System.Collections.Concurrent;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub.Tests;

/// <summary>
/// In-memory ETag store, standing in for the SQLite store at the HTTP seam.
/// </summary>
internal sealed class InMemoryETagStore : IETagStore
{
    private readonly ConcurrentDictionary<Uri, ETaggedResponse> _responses = [];

    /// <inheritdoc />
    public Task<ETaggedResponse?> GetETaggedResponseAsync(Uri url, CancellationToken cancellationToken) =>
        Task.FromResult(_responses.TryGetValue(url, out var response) ? response : null);

    /// <inheritdoc />
    public Task SaveETaggedResponseAsync(Uri url, ETaggedResponse response, CancellationToken cancellationToken)
    {
        _responses[url] = response;
        return Task.CompletedTask;
    }
}
