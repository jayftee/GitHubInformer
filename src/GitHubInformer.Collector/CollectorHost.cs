using GitHubInformer.Core;
using GitHubInformer.Data;
using GitHubInformer.GitHub;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Collector;

/// <summary>
/// Composes and runs the Collector host: settings, logging, the GitHub pipeline, the store and the <see cref="HarvestWorker"/>.
/// </summary>
public static class CollectorHost
{
    /// <summary>Runs the Collector until it is shut down; a fatal start-up or run failure is logged, then rethrown.</summary>
    /// <param name="args">The command line, read as host configuration.</param>
    /// <param name="configureServices">Changes the services after the Collector's own registrations (e.g. tests replacing GitHub), or <see langword="null"/>.</param>
    /// <param name="cancellationToken">Shuts the Collector down.</param>
    /// <returns>A task that completes when the Collector has stopped.</returns>
    public static async Task RunAsync(string[] args, Action<IServiceCollection>? configureServices = null, CancellationToken cancellationToken = default)
    {
        var builder = Host.CreateApplicationBuilder(args);

        // The Collector owns its logger so that a fatal start-up or run failure is still logged once the host is gone.
        // Start, stop and fatal events also go to the Windows Event Log (Logs:EventLogSource).
        using var logger = HostLogging.CreateLogger(builder.Configuration, builder.Environment.ContentRootPath, "collector");
        var lifecycle = logger.ForContext(HostLogging.EventLogProperty, value: true);
        builder.Logging.ClearProviders().AddConsole().AddHostLogger(logger, dispose: false);

        try
        {
            AddCollector(builder);
            configureServices?.Invoke(builder.Services);

            using var host = builder.Build();
            await host.StartAsync(cancellationToken).ConfigureAwait(false);
            lifecycle.Information("GitHub Informer Collector started.");
            await host.WaitForShutdownAsync(cancellationToken).ConfigureAwait(false);
            lifecycle.Information("GitHub Informer Collector stopped.");
        }
        catch (Exception ex)
        {
            lifecycle.Fatal(ex, "GitHub Informer Collector stopped on a fatal error.");
            throw;
        }
    }

    private static void AddCollector(HostApplicationBuilder builder)
    {
        builder.Configuration.AddJsonFile(
            Path.Combine(builder.Environment.ContentRootPath, "appsettings.Secrets.json"),
            optional: true,
            reloadOnChange: false);
        builder.AddSharedSettings();

        builder.Services.AddWindowsService(o => o.ServiceName = "GitHub Informer Collector");
        builder.Services.AddOptions<CollectorSecrets>()
            .Bind(builder.Configuration.GetSection(CollectorSecrets.SectionName))
            .Validate(s => !string.IsNullOrWhiteSpace(s.Token), "GitHub:Token (the PAT) is missing from appsettings.Secrets.json.")
            .ValidateOnStart();

        builder.Services.AddSingleton(TimeProvider.System);
        builder.Services.AddSingleton(sp =>
            new SqliteSnapshotStore(sp.GetRequiredService<IOptions<SharedSettings>>().Value.DatabasePath));
        builder.Services.AddSingleton<ISnapshotStore>(sp => sp.GetRequiredService<SqliteSnapshotStore>());
        builder.Services.AddSingleton<IETagStore>(sp => sp.GetRequiredService<SqliteSnapshotStore>());
        builder.Services.AddSingleton(sp => GitHubConnection.ForOrganization(
            sp.GetRequiredService<IOptions<SharedSettings>>().Value.GitHub.OrganizationUrl!,
            sp.GetRequiredService<IOptions<CollectorSecrets>>().Value.Token));
        builder.Services.AddTransient<ConditionalRequestHandler>();
        builder.Services.AddTransient<RateLimitHandler>();

        // Every GitHub call goes through both handlers. The client timeout is off because a rate-limit wait can outlast it;
        // RateLimitHandler times out each attempt instead.
        builder.Services.AddHttpClient<IGitHubDataSource, GitHubDataSource>(client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddHttpMessageHandler<ConditionalRequestHandler>()
            .AddHttpMessageHandler<RateLimitHandler>();
        builder.Services.AddTransient<Harvester>();
        builder.Services.AddHostedService<HarvestWorker>();
    }
}
