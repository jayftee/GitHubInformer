using GitHubInformer.Core;
using GitHubInformer.Exports;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace GitHubInformer.Web;

/// <summary>
/// The dashboard's Excel downloads. They carry no authorization metadata of their own, so the fallback policy that
/// guards the pages (an Authorized User) guards them too.
/// </summary>
public static class ExportEndpoints
{
    /// <summary>Maps the download endpoints.</summary>
    /// <param name="app">The app's endpoints.</param>
    /// <returns>The same endpoints, for chaining.</returns>
    public static IEndpointRouteBuilder MapExports(this IEndpointRouteBuilder app)
    {
        app.MapGet($"/{DashboardQuery.OpenExportPath}", DownloadOpenItemsAsync);
        app.MapGet($"/{DashboardQuery.ActivityExportPath}", DownloadActivityAsync);
        return app;
    }

    /// <summary>Serves the Open Items Export for the repo filter in the query string (<c>repos</c>, repeated; absent for all).</summary>
    /// <param name="context">The request.</param>
    /// <param name="store">The Snapshot store.</param>
    /// <param name="settings">The shared settings.</param>
    /// <param name="clock">The clock; its local time zone is the server's.</param>
    /// <returns>The workbook as a download.</returns>
    public static async Task<FileContentHttpResult> DownloadOpenItemsAsync(HttpContext context, ISnapshotStore store, IOptions<SharedSettings> settings, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        var filter = RepoFilter.Parse(context.Request.Query[DashboardQuery.ReposKey], settings.Value.GitHub.ToWatchedRepos());
        var snapshot = await store.GetLatestSnapshotAsync(context.RequestAborted).ConfigureAwait(false);
        var file = OpenItemsExport.Build(snapshot, settings.Value, filter, clock.GetUtcNow(), clock.LocalTimeZone);
        return TypedResults.File(file.Content.ToArray(), ExportFile.ContentType, file.FileName);
    }

    /// <summary>
    /// Serves the Activity Export for the period (<c>period</c>, a Period Selector value; Today when missing or unknown,
    /// as on the Activity page) and the repo filter (<c>repos</c>, repeated; absent for all) in the query string.
    /// </summary>
    /// <param name="context">The request.</param>
    /// <param name="store">The Snapshot store.</param>
    /// <param name="settings">The shared settings.</param>
    /// <param name="clock">The clock; its local time zone is the server's.</param>
    /// <returns>The workbook as a download.</returns>
    public static async Task<FileContentHttpResult> DownloadActivityAsync(HttpContext context, ISnapshotStore store, IOptions<SharedSettings> settings, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(clock);

        var filter = RepoFilter.Parse(context.Request.Query[DashboardQuery.ReposKey], settings.Value.GitHub.ToWatchedRepos());
        var kind = Period.TryParse(context.Request.Query[DashboardQuery.PeriodKey], out var parsed) ? parsed : PeriodKind.Today;
        var file = await ActivityExport.BuildAsync(store, settings.Value, kind, filter, clock.GetUtcNow(), clock.LocalTimeZone, context.RequestAborted).ConfigureAwait(false);
        return TypedResults.File(file.Content.ToArray(), ExportFile.ContentType, file.FileName);
    }
}
