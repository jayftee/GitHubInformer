using Microsoft.Extensions.Options;
using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Delivers the Digest the way the <c>Smtp</c> settings say: through the relay, or into the pickup folder when one is set.
/// It reads the settings only when sending, so commands other than <c>digest send</c> never need them.
/// </summary>
public sealed class ConfiguredDigestMailer : IDigestMailer
{
    private readonly IOptions<SmtpSettings> _settings;
    private readonly string _contentRootPath;
    private readonly TimeProvider _clock;

    /// <summary>Initializes a new instance of the <see cref="ConfiguredDigestMailer"/> class.</summary>
    /// <param name="settings">The SMTP settings.</param>
    /// <param name="contentRootPath">The folder a relative <see cref="SmtpSettings.PickupDirectory"/> is resolved against.</param>
    /// <param name="clock">The clock naming pickup files.</param>
    public ConfiguredDigestMailer(IOptions<SmtpSettings> settings, string contentRootPath, TimeProvider clock)
    {
        _settings = settings;
        _contentRootPath = contentRootPath;
        _clock = clock;
    }

    /// <inheritdoc />
    public Task SendAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        var pickupDirectory = _settings.Value.PickupDirectory;
        IDigestMailer mailer = string.IsNullOrWhiteSpace(pickupDirectory)
            ? new SmtpDigestMailer(_settings)
            : new PickupDirectoryDigestMailer(Path.GetFullPath(pickupDirectory, _contentRootPath), _clock);
        return mailer.SendAsync(message, cancellationToken);
    }
}
