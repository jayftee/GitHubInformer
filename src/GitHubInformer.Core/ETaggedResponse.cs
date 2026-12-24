namespace GitHubInformer.Core;

/// <summary>
/// A successful GitHub response kept for conditional requests.
/// </summary>
/// <param name="ETag">The <c>ETag</c> header, sent back as <c>If-None-Match</c>.</param>
/// <param name="Body">The JSON body.</param>
/// <param name="Link">The <c>Link</c> header, so paging still works when the page comes back <c>304</c>; <see langword="null"/> on a single page.</param>
public sealed record ETaggedResponse(string ETag, string Body, string? Link);
