using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Core;

/// <summary>
/// Loads the shared settings file into a host and registers <see cref="SharedSettings"/>, validated on start.
/// </summary>
public static class SharedSettingsHostExtensions
{
    /// <summary>The host setting giving the shared settings file path; a relative path is resolved against the content root.</summary>
    public const string SharedSettingsPathKey = "SharedSettingsPath";

    /// <summary>Adds the shared settings file named by the host's <c>SharedSettingsPath</c> setting and binds <see cref="SharedSettings"/>.</summary>
    /// <param name="builder">The host builder.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">The host has no <c>SharedSettingsPath</c> setting.</exception>
    public static IHostApplicationBuilder AddSharedSettings(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuredPath = builder.Configuration[SharedSettingsPathKey];
        if (string.IsNullOrWhiteSpace(configuredPath))
        {
            throw new InvalidOperationException($"The host setting '{SharedSettingsPathKey}' must give the path of githubinformer.shared.json.");
        }

        var sharedPath = Path.GetFullPath(configuredPath, builder.Environment.ContentRootPath);
        var sharedFolder = Path.GetDirectoryName(sharedPath)!;

        // Lowest precedence, so the host's own settings, environment variables and command line can still override it.
        var sharedSource = new JsonConfigurationSource { Path = sharedPath, Optional = false, ReloadOnChange = false };
        sharedSource.ResolveFileProvider();
        builder.Configuration.Sources.Insert(0, sharedSource);

        builder.Services.AddOptions<SharedSettings>()
            .Bind(builder.Configuration)
            .PostConfigure(s =>
            {
                if (!string.IsNullOrWhiteSpace(s.DatabasePath))
                {
                    s.DatabasePath = Path.GetFullPath(s.DatabasePath, sharedFolder);
                }
            })
            .ValidateOnStart();
        builder.Services.AddSingleton<IValidateOptions<SharedSettings>, SharedSettingsValidator>();
        return builder;
    }
}
