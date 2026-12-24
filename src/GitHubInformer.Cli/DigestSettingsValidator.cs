using GitHubInformer.Core;
using Microsoft.Extensions.Options;
using MimeKit;

namespace GitHubInformer.Cli;

/// <summary>
/// Validates everything the Digest needs when <c>digest send</c> runs: its recipients, and from the shared settings the sender, the optional Reply-To and the dashboard base URL.
/// </summary>
public sealed class DigestSettingsValidator : IValidateOptions<DigestSettings>
{
    private readonly IOptions<SharedSettings> _shared;

    /// <summary>Initializes a new instance of the <see cref="DigestSettingsValidator"/> class.</summary>
    /// <param name="shared">The shared settings holding the sender, Reply-To and dashboard base URL.</param>
    public DigestSettingsValidator(IOptions<SharedSettings> shared)
    {
        _shared = shared;
    }

    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, DigestSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var shared = _shared.Value;
        var failures = new List<string>();

        if (options.Recipients.Count == 0)
        {
            failures.Add("Digest:Recipients must list at least one address.");
        }

        failures.AddRange(options.Recipients.Where(r => !IsAddress(r)).Select(r => $"Digest:Recipients has an invalid address: '{r}'."));

        if (!IsAddress(shared.Email.Sender))
        {
            failures.Add($"Email:Sender in the shared settings must be an email address; it is '{shared.Email.Sender}'.");
        }

        if (!string.IsNullOrWhiteSpace(shared.Email.ReplyTo) && !IsAddress(shared.Email.ReplyTo))
        {
            failures.Add($"Email:ReplyTo in the shared settings must be an email address or empty; it is '{shared.Email.ReplyTo}'.");
        }

        if (shared.DashboardBaseUrl is not { IsAbsoluteUri: true } url || (url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp))
        {
            failures.Add("DashboardBaseUrl in the shared settings must be the dashboard's absolute http(s) URL, e.g. https://server/.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static bool IsAddress(string? text) =>
        !string.IsNullOrWhiteSpace(text) && MailboxAddress.TryParse(text, out var mailbox) && mailbox.Address.Contains('@', StringComparison.Ordinal);
}
