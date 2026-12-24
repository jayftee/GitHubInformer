using MimeKit;

namespace GitHubInformer.Cli.Tests;

/// <summary>
/// A mailer whose relay is down: every send fails with <paramref name="failureMessage"/>, or is cancelled.
/// </summary>
/// <param name="failureMessage">The failure message.</param>
/// <param name="cancel">Whether the send is cancelled instead of failing.</param>
internal sealed class FailingDigestMailer(string failureMessage = "The relay is down.", bool cancel = false) : IDigestMailer
{
    public Task SendAsync(MimeMessage message, CancellationToken cancellationToken) =>
        cancel
            ? Task.FromCanceled(new CancellationToken(canceled: true))
            : Task.FromException(new IOException(failureMessage));
}
