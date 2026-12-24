using System.Diagnostics.CodeAnalysis;

namespace GitHubInformer.Data;

/// <summary>An <c>etag</c> row as Dapper reads it.</summary>
/// <param name="ETag">The stored ETag.</param>
/// <param name="Body">The JSON body behind it.</param>
/// <param name="Link">The <c>Link</c> header, if any.</param>
[SuppressMessage("Performance", "CA1812", Justification = "Dapper creates it.")]
internal sealed record ETagRow(string ETag, string Body, string? Link);
