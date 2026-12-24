using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Delivers a composed Digest.
/// </summary>
public interface IDigestMailer
{
    /// <summary>Delivers the message to its recipients.</summary>
    /// <param name="message">The Digest.</param>
    /// <param name="cancellationToken">Cancels the delivery.</param>
    /// <returns>A task that completes once the message is handed over.</returns>
    Task SendAsync(MimeMessage message, CancellationToken cancellationToken);
}
