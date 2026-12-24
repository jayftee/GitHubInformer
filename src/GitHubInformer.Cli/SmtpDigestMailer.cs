using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Sends the Digest through the SMTP relay with MailKit, secured as <see cref="SmtpSettings.Security"/> says (plain by default), authenticating only when credentials are configured.
/// </summary>
public sealed class SmtpDigestMailer : IDigestMailer
{
    private readonly IOptions<SmtpSettings> _settings;

    /// <summary>Initializes a new instance of the <see cref="SmtpDigestMailer"/> class.</summary>
    /// <param name="settings">The relay settings.</param>
    public SmtpDigestMailer(IOptions<SmtpSettings> settings)
    {
        _settings = settings;
    }

    /// <inheritdoc />
    public async Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        var settings = _settings.Value;
        using var client = new SmtpClient();
        await client.ConnectAsync(settings.Host, settings.Port, settings.SecureSocketOptions, cancellationToken).ConfigureAwait(false);
        if (!string.IsNullOrEmpty(settings.UserName))
        {
            await client.AuthenticateAsync(settings.UserName, settings.Password ?? string.Empty, cancellationToken).ConfigureAwait(false);
        }

        await client.SendAsync(new SendRequest(message), cancellationToken).ConfigureAwait(false);
        await client.DisconnectAsync(quit: true, cancellationToken).ConfigureAwait(false);
    }
}
