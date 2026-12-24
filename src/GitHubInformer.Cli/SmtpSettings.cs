namespace GitHubInformer.Cli;

/// <summary>
/// The Cli's <c>Smtp</c> settings: the relay the Digest goes through. Optional credentials belong in <c>appsettings.Secrets.json</c>.
/// </summary>
public sealed class SmtpSettings
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Smtp";

    /// <summary>Gets or sets the relay host.</summary>
    public string Host { get; set; } = "xmail.gov.ab.ca";

    /// <summary>Gets or sets the relay port.</summary>
    public int Port { get; set; } = 25;

    /// <summary>
    /// Gets or sets how the connection to the relay is secured: <c>None</c> (plain, the default: the internal relay is
    /// anonymous), <c>StartTlsWhenAvailable</c>, <c>StartTls</c> or <c>SslOnConnect</c>. Any TLS option validates the
    /// relay's certificate, including revocation.
    /// </summary>
    public string Security { get; set; } = "None";

    /// <summary>Gets the MailKit option for <see cref="Security"/>; <see cref="SmtpSettingsValidator"/> rejects unknown values first.</summary>
    public MailKit.Security.SecureSocketOptions SecureSocketOptions =>
        TryParseSecurity(Security, out var option)
            ? option
            : throw new InvalidOperationException($"Unknown Smtp:Security value '{Security}'.");

    /// <summary>Gets or sets the user name, when the relay ever needs authentication; none today.</summary>
    public string? UserName { get; set; }

    /// <summary>Gets or sets the password that goes with <see cref="UserName"/>.</summary>
    public string? Password { get; set; }

    /// <summary>
    /// Gets or sets a folder that receives each Digest as an <c>.eml</c> file instead of sending it, for local checks;
    /// relative to the Cli's folder. Empty to send through the relay.
    /// </summary>
    public string? PickupDirectory { get; set; }

    /// <summary>Gets the <see cref="Security"/> values that are accepted, in the order they are listed in messages.</summary>
    internal static IReadOnlyList<MailKit.Security.SecureSocketOptions> AllowedSecurity { get; } =
    [
        MailKit.Security.SecureSocketOptions.None,
        MailKit.Security.SecureSocketOptions.StartTlsWhenAvailable,
        MailKit.Security.SecureSocketOptions.StartTls,
        MailKit.Security.SecureSocketOptions.SslOnConnect,
    ];

    /// <summary>Parses a <see cref="Security"/> value by name (case-insensitive); numbers and other MailKit options are rejected.</summary>
    /// <param name="value">The configured value.</param>
    /// <param name="option">The matching MailKit option.</param>
    /// <returns><see langword="true"/> when <paramref name="value"/> names an allowed option.</returns>
    internal static bool TryParseSecurity(string? value, out MailKit.Security.SecureSocketOptions option)
    {
        option = default;
        foreach (var allowed in AllowedSecurity)
        {
            if (string.Equals(value, allowed.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                option = allowed;
                return true;
            }
        }

        return false;
    }
}
