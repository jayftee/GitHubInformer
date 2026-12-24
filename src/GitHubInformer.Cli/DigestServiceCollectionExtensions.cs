using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli;

/// <summary>
/// Registers the <c>digest send</c> command, what composes the Digest, and the settings and mailer it needs. The settings are validated only when <c>digest send</c> runs.
/// </summary>
public static class DigestServiceCollectionExtensions
{
    /// <summary>Registers the <c>digest send</c> command.</summary>
    /// <param name="services">The services.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddDigest(this IServiceCollection services)
    {
        services.AddSingleton<DigestComposer>();
        services.AddSingleton<ICliCommand, DigestSendCommand>();
        return services;
    }

    /// <summary>
    /// Binds the <c>Smtp</c> and <c>Digest</c> settings with their validators, and registers the <see cref="IDigestMailer"/> they configure.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The configuration holding the <c>Smtp</c> and <c>Digest</c> sections.</param>
    /// <param name="contentRootPath">The folder a relative <see cref="SmtpSettings.PickupDirectory"/> is resolved against.</param>
    /// <returns>The same services.</returns>
    public static IServiceCollection AddDigestSettings(this IServiceCollection services, IConfiguration configuration, string contentRootPath)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        services.AddOptions<SmtpSettings>().Bind(configuration.GetSection(SmtpSettings.SectionName));
        services.AddSingleton<IValidateOptions<SmtpSettings>, SmtpSettingsValidator>();
        services.AddOptions<DigestSettings>().Bind(configuration.GetSection(DigestSettings.SectionName));
        services.AddSingleton<IValidateOptions<DigestSettings>, DigestSettingsValidator>();
        services.AddSingleton<IDigestMailer>(sp => new ConfiguredDigestMailer(
            sp.GetRequiredService<IOptions<SmtpSettings>>(),
            contentRootPath,
            sp.GetRequiredService<TimeProvider>()));
        return services;
    }
}
