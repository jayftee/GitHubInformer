using System.Net;
using System.Net.Http.Headers;
using System.Text;
using GitHubInformer.Core;

namespace GitHubInformer.GitHub;

/// <summary>
/// Makes every GitHub GET conditional: sends the stored ETag as <c>If-None-Match</c> and turns a <c>304 Not Modified</c> back into the stored response.
/// Works per request URL, so each page of a paged request has its own ETag and a <c>304</c> page still carries its <c>Link</c> to the next page.
/// </summary>
public sealed class ConditionalRequestHandler : DelegatingHandler
{
    private readonly IETagStore _etags;

    /// <summary>Initializes a new instance of the <see cref="ConditionalRequestHandler"/> class.</summary>
    /// <param name="etags">Where ETags and the responses behind them are kept between Harvests.</param>
    public ConditionalRequestHandler(IETagStore etags)
    {
        _etags = etags;
    }

    /// <inheritdoc />
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Method != HttpMethod.Get || request.RequestUri is not { } url)
        {
            return await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        }

        var stored = await _etags.GetETaggedResponseAsync(url, cancellationToken).ConfigureAwait(false);
        if (stored is not null)
        {
            request.Headers.TryAddWithoutValidation("If-None-Match", stored.ETag);
        }

        var response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.NotModified && stored is not null)
        {
            Reuse(response, stored);
            return response;
        }

        if (response.IsSuccessStatusCode && response.Headers.ETag is { } etag)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);
            var link = response.Headers.TryGetValues("Link", out var links) ? string.Join(", ", links) : null;
            await _etags.SaveETaggedResponseAsync(url, new ETaggedResponse(etag.ToString(), body, link), cancellationToken).ConfigureAwait(false);
        }

        return response;
    }

    private static void Reuse(HttpResponseMessage response, ETaggedResponse stored)
    {
        response.StatusCode = HttpStatusCode.OK;
        response.ReasonPhrase = null;
        response.Content.Dispose();
        response.Content = new StringContent(stored.Body, Encoding.UTF8, new MediaTypeHeaderValue("application/json"));
        response.Headers.Remove("Link");
        if (stored.Link is not null)
        {
            response.Headers.TryAddWithoutValidation("Link", stored.Link);
        }
    }
}
