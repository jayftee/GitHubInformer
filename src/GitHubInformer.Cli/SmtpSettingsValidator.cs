using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli;

/// <summary>
/// Validates the SMTP settings when <c>digest send</c> runs.
/// </summary>
public sealed class SmtpSettingsValidator : IValidateOptions<SmtpSettings>
{
    /// <inheritdoc />
    public ValidateOptionsResult Validate(string? name, SmtpSettings options)
    {
        ArgumentNullException.ThrowIfNull(options);
        var failures = new List<string>();
        if (string.IsNullOrWhiteSpace(options.Host) && string.IsNullOrWhiteSpace(options.PickupDirectory))
        {
            failures.Add("Smtp:Host must name the SMTP relay (or set Smtp:PickupDirectory for local checks).");
        }

        if (options.Port is < 1 or > 65535)
        {
            failures.Add($"Smtp:Port must be between 1 and 65535; it is {options.Port}.");
        }

        if (string.IsNullOrEmpty(options.UserName) != string.IsNullOrEmpty(options.Password))
        {
            failures.Add("Smtp:UserName and Smtp:Password must be set together (in appsettings.Secrets.json), or both left out.");
        }

        if (!SmtpSettings.TryParseSecurity(options.Security, out _))
        {
            failures.Add($"Smtp:Security must be one of {string.Join(", ", SmtpSettings.AllowedSecurity)}; it is '{options.Security}'.");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
