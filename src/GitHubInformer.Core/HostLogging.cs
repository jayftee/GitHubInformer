using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;
using Serilog.Formatting.Compact;

namespace GitHubInformer.Core;

/// <summary>
/// Serilog set-up shared by every host: rolling daily compact-JSON files under the <c>Logs</c> settings, and an optional
/// Windows Event Log for events marked with <see cref="EventLogProperty"/> and for fatal events.
/// </summary>
public static class HostLogging
{
    /// <summary>The settings section holding <c>Folder</c>, <c>RetentionDays</c> and <c>EventLogSource</c>.</summary>
    public const string SectionName = "Logs";

    /// <summary>The number of daily log files kept when <c>Logs:RetentionDays</c> is not set.</summary>
    public const int DefaultRetentionDays = 30;

    /// <summary>A log event property that also sends the event to the Windows Event Log (when <c>Logs:EventLogSource</c> is set).</summary>
    public const string EventLogProperty = "EventLog";

    /// <summary>Creates the host's logger from its <c>Logs</c> settings.</summary>
    /// <param name="configuration">The host configuration.</param>
    /// <param name="contentRootPath">The host's content root; a relative <c>Logs:Folder</c> is resolved against it.</param>
    /// <param name="hostName">The host name, used as the log file name prefix (e.g. <c>collector</c>).</param>
    /// <returns>The logger; the caller disposes it to flush the files.</returns>
    /// <exception cref="InvalidOperationException"><c>Logs:Folder</c> is not set.</exception>
    public static Logger CreateLogger(IConfiguration configuration, string contentRootPath, string hostName)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        var section = configuration.GetSection(SectionName);
        var folder = section["Folder"];
        if (string.IsNullOrWhiteSpace(folder))
        {
            throw new InvalidOperationException($"The host setting '{SectionName}:Folder' must give the logs folder.");
        }

        var path = Path.Combine(Path.GetFullPath(folder, contentRootPath), $"{hostName}-.log");
        var retentionDays = section.GetValue("RetentionDays", DefaultRetentionDays);
        var loggerConfiguration = new LoggerConfiguration()
            .MinimumLevel.Verbose()
            .Enrich.FromLogContext()
            .WriteTo.File(new CompactJsonFormatter(), path, rollingInterval: RollingInterval.Day, retainedFileCountLimit: retentionDays);

        var eventLogSource = section["EventLogSource"];
        if (!string.IsNullOrWhiteSpace(eventLogSource))
        {
            // manageEventSource is false: the source is registered once by an administrator (see docs/operations.md). If it
            // is missing, the write fails inside Serilog and is dropped, so the host keeps running.
            loggerConfiguration.WriteTo.Logger(eventLog => eventLog
                .Filter.ByIncludingOnly(e => e.Level == LogEventLevel.Fatal || e.Properties.ContainsKey(EventLogProperty))
                .WriteTo.EventLog(eventLogSource, logName: "Application", manageEventSource: false, formatProvider: CultureInfo.InvariantCulture));
        }

        return loggerConfiguration.CreateLogger();
    }

    /// <summary>Adds the host's file logging (see <see cref="CreateLogger"/>); the logger is disposed with the host.</summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="hostName">The host name, used as the log file name prefix (e.g. <c>web</c>).</param>
    /// <returns>The same builder.</returns>
    public static IHostApplicationBuilder AddHostLogging(this IHostApplicationBuilder builder, string hostName)
    {
        ArgumentNullException.ThrowIfNull(builder);
#pragma warning disable CA2000 // The logger provider owns the logger (dispose: true) and is disposed with the host.
        builder.Logging.AddHostLogger(CreateLogger(builder.Configuration, builder.Environment.ContentRootPath, hostName), dispose: true);
#pragma warning restore CA2000
        return builder;
    }

    /// <summary>
    /// Adds a logger from <see cref="CreateLogger"/> as a logging provider. Unlike Serilog's own <c>AddSerilog</c>, the
    /// host's <c>Logging:LogLevel</c> settings still filter what reaches it.
    /// </summary>
    /// <param name="logging">The logging builder.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="dispose">Whether the host disposes the logger; false when the caller owns it.</param>
    /// <returns>The same logging builder.</returns>
    public static ILoggingBuilder AddHostLogger(this ILoggingBuilder logging, Logger logger, bool dispose)
    {
        ArgumentNullException.ThrowIfNull(logging);
        logging.Services.AddSingleton<ILoggerProvider>(_ => new SerilogLoggerProvider(logger, dispose));
        return logging;
    }
}
