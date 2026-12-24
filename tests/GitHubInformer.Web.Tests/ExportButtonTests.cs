using GitHubInformer.Core;
using GitHubInformer.Web.Components.Filter;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GitHubInformer.Web.Tests;

public sealed class ExportButtonTests
{
    [Fact]
    public async Task ExportButton_LinksToTheOpenItemsExportForTheRepoFilter()
    {
        var watched = new[] { new WatchedRepo("alpha"), new WatchedRepo("beta") };

        var html = await RenderAsync(new DashboardQuery(RepoFilter.Parse(["beta"], watched)));

        Assert.Contains("href=\"export/open?repos=beta\"", html, StringComparison.Ordinal);
        Assert.Contains("Export to Excel", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportButton_ForTheActivityPage_LinksToTheActivityExportForThePeriodAndRepoFilter()
    {
        var watched = new[] { new WatchedRepo("alpha"), new WatchedRepo("beta") };
        var query = new DashboardQuery(RepoFilter.Parse(["beta"], watched)) { ActivityPeriod = PeriodKind.Yesterday };

        var html = await RenderAsync(query, activity: true);

        Assert.Contains("href=\"export/activity?repos=beta&amp;period=yesterday\"", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportButton_InTvMode_IsNotShown()
    {
        var html = await RenderAsync(new DashboardQuery(RepoFilter.All, Tv: true));
        var activityHtml = await RenderAsync(new DashboardQuery(RepoFilter.All, Tv: true), activity: true);

        Assert.DoesNotContain("Export to Excel", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Export to Excel", activityHtml, StringComparison.Ordinal);
    }

    private static async Task<string> RenderAsync(DashboardQuery query, bool activity = false)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(CascadingValue<DashboardQuery>.Value)] = query,
                [nameof(CascadingValue<DashboardQuery>.ChildContent)] = (RenderFragment)(b =>
                {
                    b.OpenComponent<ExportButton>(0);
                    b.AddComponentParameter(1, nameof(ExportButton.Activity), activity);
                    b.CloseComponent();
                }),
            });
            var output = await renderer.RenderComponentAsync<CascadingValue<DashboardQuery>>(parameters);
            return output.ToHtmlString();
        });
    }
}
