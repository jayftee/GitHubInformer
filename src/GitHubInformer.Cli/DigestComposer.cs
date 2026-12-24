using GitHubInformer.Core;
using GitHubInformer.Exports;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Composes the Digest from the stored Snapshot and Activity: a plain-text body and the exports the request asks for,
/// built by the same builders as the dashboard's downloads. It only reads the database; it never calls GitHub.
/// </summary>
public sealed class DigestComposer
{
    private readonly ISnapshotStore _store;
    private readonly IOptions<SharedSettings> _shared;
    private readonly IOptions<DigestSettings> _digest;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="DigestComposer"/> class.</summary>
    /// <param name="store">The Snapshot store, only read.</param>
    /// <param name="shared">The shared settings: Watched Repos, stale threshold, dashboard base URL, sender and Reply-To.</param>
    /// <param name="digest">The Digest settings: recipients.</param>
    /// <param name="clock">The clock ending ongoing periods, judging staleness and showing local times.</param>
    public DigestComposer(ISnapshotStore store, IOptions<SharedSettings> shared, IOptions<DigestSettings> digest, TimeProvider clock)
    {
        _store = store;
        _shared = shared;
        _digest = digest;
        _clock = clock;
    }

    /// <summary>Composes the Digest.</summary>
    /// <param name="request">What to attach.</param>
    /// <param name="cancellationToken">Cancels the database reads.</param>
    /// <returns>The message, ready to send. The caller disposes it.</returns>
    public async Task<MimeMessage> ComposeAsync(DigestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var shared = _shared.Value;
        var now = _clock.GetUtcNow();
        var timeZone = _clock.LocalTimeZone;
        var snapshot = await _store.GetLatestSnapshotAsync(cancellationToken).ConfigureAwait(false);
        var overview = Overview(shared.DashboardBaseUrl
            ?? throw new InvalidOperationException("DashboardBaseUrl is not set in the shared settings."));
        var activityPage = new Uri(overview, new DashboardQuery(RepoFilter.All) { ActivityPeriod = request.Period }.ActivityHref());

        var attachments = new List<ExportFile>();
        var content = new DigestContent(SnapshotCounts.From(snapshot, shared, now), shared.StaleWarningAfterMinutes, overview, activityPage, timeZone);
        if (request.Period is { } kind)
        {
            var report = await ActivityReport.ReadAsync(_store, snapshot, shared, kind, RepoFilter.All, now, timeZone, cancellationToken).ConfigureAwait(false);
            var file = ActivityExport.Build(report, snapshot, shared, RepoFilter.All, now, timeZone);
            attachments.Add(file);
            content = content with { Activity = (report, file.FileName) };
        }

        if (request.Open)
        {
            var file = OpenItemsExport.Build(snapshot, shared, RepoFilter.All, now, timeZone);
            attachments.Add(file);
            content = content with { OpenItemsFileName = file.FileName };
        }

        var body = new BodyBuilder { TextBody = DigestText.Format(content) };
        foreach (var file in attachments)
        {
            var stream = new MemoryStream(file.Content.ToArray(), writable: false);
            await using (stream.ConfigureAwait(false))
            {
                await body.Attachments.AddAsync(file.FileName, stream, ContentType.Parse(ExportFile.ContentType), cancellationToken).ConfigureAwait(false);
            }
        }

        var message = new MimeMessage();
        message.From.Add(MailboxAddress.Parse(shared.Email.Sender));
        if (!string.IsNullOrWhiteSpace(shared.Email.ReplyTo))
        {
            message.ReplyTo.Add(MailboxAddress.Parse(shared.Email.ReplyTo));
        }

        message.To.AddRange(_digest.Value.Recipients.Select(MailboxAddress.Parse));
        message.Subject = content.Subject;
        message.Date = now;
        message.Body = body.ToMessageBody();
        return message;
    }

    // A base URL without a trailing slash would make relative links resolve beside it, not under it.
    private static Uri Overview(Uri baseUrl) =>
        baseUrl.AbsoluteUri.EndsWith('/') ? baseUrl : new Uri(baseUrl.AbsoluteUri + "/");
}
