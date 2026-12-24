using GitHubInformer.Core;
using GitHubInformer.Data;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Cli;

/// <summary>
/// The Cli process: builds the host from the settings in the content root, validates the shared settings, then runs the command named by the arguments.
/// </summary>
public static class CliApplication
{
    /// <summary>Runs the Cli.</summary>
    /// <param name="args">The process arguments: the command and its options.</param>
    /// <param name="contentRootPath">The folder holding <c>appsettings.json</c>; relative settings paths are resolved against it.</param>
    /// <param name="standardOutput">Standard output.</param>
    /// <param name="standardError">Standard error.</param>
    /// <returns>The process exit code: 0 on success, 1 for invalid settings or a failed command, 2 for an unknown command or invalid options.</returns>
    public static async Task<int> RunAsync(string[] args, string contentRootPath, TextWriter standardOutput, TextWriter standardError)
    {
        ArgumentNullException.ThrowIfNull(standardError);

        using var host = CreateBuilder(contentRootPath).Build();
        try
        {
            await host.StartAsync().ConfigureAwait(false);
        }
        catch (OptionsValidationException ex)
        {
            await standardError.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 1;
        }

        var lifetime = host.Services.GetRequiredService<IHostApplicationLifetime>();
        var exitCode = await host.Services.GetRequiredService<CliCommandRunner>()
            .RunAsync(args, standardOutput, standardError, lifetime.ApplicationStopping)
            .ConfigureAwait(false);
        await host.StopAsync().ConfigureAwait(false);
        return exitCode;
    }

    private static HostApplicationBuilder CreateBuilder(string contentRootPath)
    {
        // The command line is the Cli's own grammar, so it is not passed to configuration.
        var builder = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = contentRootPath,
        });

        // Optional SMTP credentials (Smtp:UserName / Smtp:Password); the relay needs none today.
        builder.Configuration.AddJsonFile(
            Path.Combine(builder.Environment.ContentRootPath, "appsettings.Secrets.json"),
            optional: true,
            reloadOnChange: false);
        builder.AddSharedSettings();
        builder.AddHostLogging("cli");
        builder.Logging.AddConsole(o => o.LogToStandardErrorThreshold = LogLevel.Trace);

        // digest send reports its own failure as one line on standard error; its log entries (with the full error)
        // go to the log file only, so the console does not repeat them with a stack trace.
        builder.Logging.AddFilter<Microsoft.Extensions.Logging.Console.ConsoleLoggerProvider>(typeof(DigestSendCommand).FullName, LogLevel.None);
        builder.Services.Configure<ConsoleLifetimeOptions>(o => o.SuppressStatusMessages = true);

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton<ISnapshotStore>(sp =>
            new SqliteSnapshotStore(sp.GetRequiredService<IOptions<SharedSettings>>().Value.DatabasePath));
        builder.Services.AddSingleton<CliCommandRunner>();
        builder.Services.AddSingleton<ICliCommand, SnapshotCommand>();

        builder.Services.AddDigest();
        builder.Services.AddDigestSettings(builder.Configuration, builder.Environment.ContentRootPath);
        return builder;
    }
}
